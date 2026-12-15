using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Json;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using ToeicMaster.API.Data;
using ToeicMaster.API.Entities;
using ToeicMaster.API.Models;
using ToeicMaster.API.Models.Exam;
using ToeicMaster.API.Services;

namespace ToeicMaster.API.Controllers
{
    [Route("api/v1/[controller]")]
    [ApiController]
    public class TestsController : ControllerBase
    {
        private readonly ToeicScoreService _scoreService;
        private readonly DapperContext _dapperContext;
        private readonly AppDbContext _efContext;
        private readonly IDistributedCache _cache;
        private readonly AiExplanationService _aiService;
        private readonly IPremiumService _premiumService;

        /// <summary>
        /// Bumped whenever cached result payloads become stale (e.g. a passage translation is saved).
        /// It is part of every result cache key, so old entries are simply never read again.
        /// </summary>
        private static long _resultCacheVersion;

        /// <summary>
        /// One gate per attempt GUID so concurrent requests (React StrictMode runs effects twice in dev,
        /// and two tabs also race) do not all rebuild the same heavy result payload at the same time.
        /// </summary>
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> ResultBuildGates = new();

        // Key includes the owner id: a cached payload must never be served to another user.
        private static string ResultCacheKey(int userId, Guid attemptGuid) =>
            $"test_result_v{Interlocked.Read(ref _resultCacheVersion)}_{userId}_{attemptGuid}";

        /// <summary>Invalidates every cached result payload (cheap: only bumps a version number).</summary>
        internal static void InvalidateResultCache() =>
            Interlocked.Increment(ref _resultCacheVersion);

        public TestsController(
            DapperContext dapperContext,
            AppDbContext efContext,
            IDistributedCache cache,
            AiExplanationService aiService,
            IPremiumService premiumService,
            ToeicScoreService scoreService
        )
        {
            _dapperContext = dapperContext;
            _efContext = efContext;
            _cache = cache;
            _aiService = aiService;
            _premiumService = premiumService;
            _scoreService = scoreService;
        }

        // 1. GET LIST
        [HttpGet]
        public async Task<IActionResult> GetTests(
            [FromQuery] int page = 1,
            [FromQuery] int limit = 10,
            [FromQuery] string? search = null
        )
        {
            var skip = (page - 1) * limit;
            var userId = GetUserIdOrNull();
            var isPremium = await IsPremiumUserAsync(userId);
            var sql =
                @"
                SELECT Id, TestGuid, Title, Slug, Duration, TotalQuestions, IsExplanationPremiumRequired
                FROM Tests
                WHERE (@Search IS NULL OR Title LIKE '%' + @Search + '%')
                ORDER BY Id ASC
                OFFSET @Skip ROWS FETCH NEXT @Limit ROWS ONLY;
                SELECT COUNT(*) FROM Tests WHERE (@Search IS NULL OR Title LIKE '%' + @Search + '%');";

            using (var connection = _dapperContext.CreateConnection())
            {
                using (
                    var multi = await connection.QueryMultipleAsync(
                        sql,
                        new
                        {
                            Skip = skip,
                            Limit = limit,
                            Search = search,
                        }
                    )
                )
                {
                    var tests = await multi.ReadAsync<TestSummaryDto>();
                    var totalRecord = await multi.ReadFirstAsync<int>();
                    var testList = tests.Select(t =>
                    {
                        t.CanViewExplanation = !t.IsExplanationPremiumRequired || isPremium;
                        return t;
                    }).ToList();
                    return Ok(
                        new
                        {
                            data = testList,
                            pagination = new
                            {
                                page,
                                limit,
                                totalRecord,
                                totalPages = (int)Math.Ceiling((double)totalRecord / limit),
                            },
                        }
                    );
                }
            }
        }

        private int? GetUserIdOrNull()
        {
            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(userIdStr, out var userId) ? userId : null;
        }

        /// <summary>
        /// Parses "1,2,5" into a distinct, ordered list of valid part numbers (1-7).
        /// Empty/invalid input returns an empty list, meaning "all parts".
        /// </summary>
        private static List<int> ParsePartNumbers(string? parts)
        {
            if (string.IsNullOrWhiteSpace(parts))
                return new List<int>();

            return parts
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(p => int.TryParse(p, out var n) ? n : (int?)null)
                .Where(n => n.HasValue && n.Value >= 1 && n.Value <= 7)
                .Select(n => n!.Value)
                .Distinct()
                .OrderBy(n => n)
                .ToList();
        }

        /// <summary>
        /// Parses "131,136,146" into a distinct, ordered list of question IDs.
        /// Empty/invalid input returns an empty list.
        /// </summary>
        private static List<int> ParseQuestionIds(string? flags)
        {
            if (string.IsNullOrWhiteSpace(flags))
                return new List<int>();

            return flags
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(f => int.TryParse(f, out var n) ? n : (int?)null)
                .Where(n => n.HasValue && n.Value > 0)
                .Select(n => n!.Value)
                .Distinct()
                .OrderBy(n => n)
                .ToList();
        }

        private async Task<bool> IsPremiumUserAsync(int? userId)
        {
            return await _premiumService.IsPremiumUserAsync(userId);
        }

        // Public endpoint - UUID only
        [HttpGet("{testGuid:guid}/full")]
        public async Task<IActionResult> GetTestFull(Guid testGuid, [FromQuery] string? parts = null)
        {
            var test = await _efContext.Tests.AsNoTracking().FirstOrDefaultAsync(t => t.TestGuid == testGuid);
            if (test == null)
                return NotFound(new { message = "Không tìm thấy đề thi." });

            return await BuildTestFullDataAsync(test.Id, parts);
        }

        // Public endpoint - metadata only, NO questions/answers.
        // Used by the test overview page (choose parts), which only needs the title and the
        // part breakdown. Before this existed that page downloaded the whole exam via /full.
        [HttpGet("{testGuid:guid}/summary")]
        public async Task<IActionResult> GetTestSummary(Guid testGuid)
        {
            var info = await _efContext
                .Tests
                .AsNoTracking()
                .Where(t => t.TestGuid == testGuid)
                .Select(t => new TestInfoDto
                {
                    Id = t.Id,
                    TestGuid = t.TestGuid,
                    Title = t.Title,
                    Duration = t.Duration ?? 0,
                    TotalQuestions = t.TotalQuestions ?? 0,
                    IsExplanationPremiumRequired = t.IsExplanationPremiumRequired,
                })
                .FirstOrDefaultAsync();

            if (info == null)
                return NotFound(new { message = "Không tìm thấy đề thi." });

            // Số câu theo từng Part (1 query nhỏ, 7 dòng) để client không phải hardcode.
            info.Parts = await _efContext
                .Parts
                .AsNoTracking()
                .Where(p => p.TestId == info.Id)
                .OrderBy(p => p.PartNumber)
                .Select(p => new PartSummaryDto
                {
                    PartNumber = p.PartNumber ?? 0,
                    Name = p.Name,
                    QuestionCount = p.QuestionGroups.SelectMany(g => g.Questions).Count(),
                })
                .ToListAsync();

            return Ok(info);
        }

#if DEBUG
        // Internal endpoint for testing - Development only
        [HttpGet("internal/tests/{id:int}/full")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetTestFullById(int id, [FromQuery] string? parts = null)
        {
            var test = await _efContext.Tests.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
            if (test == null)
                return NotFound(new { message = "Không tìm thấy đề thi." });

            return await BuildTestFullDataAsync(id, parts);
        }
#endif

        // Shared method to build test full data
        private async Task<IActionResult> BuildTestFullDataAsync(int testId, string? parts)
        {
            // 1. Phân tách chuỗi "1,2,5" thành danh sách số nguyên [1, 2, 5]
            List<int> partNumbers = new List<int>();
            if (!string.IsNullOrEmpty(parts))
            {
                try
                {
                    partNumbers = parts.Split(',').Select(int.Parse).ToList();
                }
                catch
                {
                    return BadRequest(
                        new
                        {
                            message = "Định dạng danh sách Part không hợp lệ (ví dụ đúng: 1,2,5)",
                        }
                    );
                }
            }

            // 2. Tạo Cache Key động dựa trên danh sách Part để tránh lấy nhầm dữ liệu
            string cacheKey =
                $"test_full_{testId}" + (partNumbers.Any() ? $"_p{string.Join(",", partNumbers)}" : "");

            var cachedBytes = await _cache.GetAsync(cacheKey);
            if (cachedBytes != null)
            {
                var cachedData = JsonSerializer.Deserialize<TestDetailDto>(cachedBytes);
                return Ok(new { success = true, data = cachedData });
            }

            // 3. Sửa câu lệnh SQL để thêm điều kiện lọc p.PartNumber
            var sql =
                @"
        SELECT t.Id AS TestId, t.Title, t.Duration,
               p.Id AS PartId, p.Name AS PartName, p.PartNumber,
               qg.Id AS GroupId, qg.TextContent, qg.ImageUrl, qg.AudioUrl, qg.AudioDuration,
               q.Id AS QuestionId, q.QuestionNo, q.Content AS QuestionContent,
               a.Label, a.Content AS AnswerContent
        FROM Tests t
        JOIN Parts p ON t.Id = p.TestId
        JOIN QuestionGroups qg ON p.Id = qg.PartId
        JOIN Questions q ON qg.Id = q.GroupId
        JOIN Answers a ON q.Id = a.QuestionId
        WHERE t.Id = @Id ";

            if (partNumbers.Any())
            {
                sql += " AND p.PartNumber IN @PartNumbers ";
            }

            sql += " ORDER BY p.PartNumber, q.QuestionNo, a.Label";

            using (var connection = _dapperContext.CreateConnection())
            {
                var flatData = await connection.QueryAsync<dynamic>(
                    sql,
                    new { Id = testId, PartNumbers = partNumbers }
                );

                if (!flatData.Any())
                    return NotFound(new { message = "Không tìm thấy nội dung phù hợp" });

                var firstRow = flatData.First();
                int resolvedTestId = (int)firstRow.TestId;
                var testGuidValue = await _efContext.Tests
                    .AsNoTracking()
                    .Where(t => t.Id == resolvedTestId)
                    .Select(t => t.TestGuid)
                    .FirstOrDefaultAsync();

                var testDetail = new TestDetailDto
                {
                    Id = firstRow.TestId,
                    TestGuid = testGuidValue,
                    Title = firstRow.Title,
                    Duration = firstRow.Duration,
                    Parts = flatData
                        .GroupBy(r => r.PartId)
                        .Select(gPart => new PartDto
                        {
                            Id = gPart.Key,
                            Name = gPart.First().PartName,
                            Groups = gPart
                                .GroupBy(r => r.GroupId)
                                .Select(gGroup => new GroupDto
                                {
                                    Id = gGroup.Key,
                                    TextContent = gGroup.First().TextContent,
                                    ImageUrl = gGroup.First().ImageUrl,
                                    AudioUrl = gGroup.First().AudioUrl,
                                    AudioDuration = gGroup.First().AudioDuration,
                                    Questions = gGroup
                                        .GroupBy(r => r.QuestionId)
                                        .Select(gQuestion => new QuestionDto
                                        {
                                            Id = gQuestion.Key,
                                            QuestionNo = gQuestion.First().QuestionNo,
                                            Content = gQuestion.First().QuestionContent,
                                            Answers = gQuestion
                                                .Select(a => new AnswerDto
                                                {
                                                    Label = a.Label,
                                                    Content = a.AnswerContent,
                                                })
                                                .ToList(),
                                        })
                                        .ToList(),
                                })
                                .ToList(),
                        })
                        .ToList(),
                };

                var serializedData = JsonSerializer.SerializeToUtf8Bytes(testDetail);
                await _cache.SetAsync(cacheKey, serializedData, new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30)
                });
                return Ok(new { success = true, data = testDetail });
            }
        }

        // 3. SUBMIT
        [HttpPost("submit")]
        public async Task<IActionResult> SubmitTest([FromBody] SubmitTestRequest request)
        {
            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdStr == null)
                return Unauthorized();
            var userId = int.Parse(userIdStr);

            // Which parts did the user actually choose? (e.g. "5" or "1,2,3")
            var selectedParts = ParsePartNumbers(request.Parts);

            // All parts that exist in this test - used to distinguish full vs partial attempts
            var testPartNumbers = await _efContext.Parts
                .AsNoTracking()
                .Where(p => p.TestId == request.TestId && p.PartNumber != null)
                .Select(p => p.PartNumber!.Value)
                .Distinct()
                .ToListAsync();

            var isFullTest = selectedParts.Count == 0 ||
                             new HashSet<int>(testPartNumbers).SetEquals(selectedParts);

            // Lấy thông tin câu hỏi kèm theo Part để biết câu đó là Listening hay Reading
            var questionsQuery = _efContext
                .Questions.Include(q => q.Group)
                    .ThenInclude(g => g.Part)
                .Where(q => q.Group.Part.TestId == request.TestId);

            if (selectedParts.Count > 0)
            {
                questionsQuery = questionsQuery.Where(q =>
                    selectedParts.Contains(q.Group.Part.PartNumber ?? 0));
            }

            var questionsInfo = await questionsQuery.ToDictionaryAsync(
                q => q.Id,
                q => new { q.CorrectOption, q.Group.Part.PartNumber }
            );

            int listeningCorrect = 0;
            int readingCorrect = 0;
            var userAnswersEntities = new List<UserAnswer>();

            // Tạo attempt trước
            var attempt = new TestAttempt
            {
                UserId = userId,
                TestId = request.TestId,
                StartedAt = DateTime.UtcNow.AddMinutes(-120),
                CompletedAt = DateTime.UtcNow,
                TimeTaken = request.Duration,
                Status = "COMPLETED",
                Parts = isFullTest ? null : string.Join(",", selectedParts.OrderBy(p => p)),
                // Question IDs the user flagged for later review (null when none)
                Flags = request.Flags is { Count: > 0 }
                    ? string.Join(",", request.Flags.Where(id => id > 0).Distinct().OrderBy(id => id))
                    : null,
            };

            _efContext.TestAttempts.Add(attempt);
            await _efContext.SaveChangesAsync();

            foreach (var ans in request.Answers)
            {
                bool isCorrect = false;
                if (questionsInfo.TryGetValue(ans.QuestionId, out var qInfo))
                {
                    if (qInfo.CorrectOption == ans.SelectedOption)
                    {
                        isCorrect = true;
                        // Part 1-4 là Listening, Part 5-7 là Reading
                        if (qInfo.PartNumber <= 4)
                            listeningCorrect++;
                        else
                            readingCorrect++;
                    }
                }
                userAnswersEntities.Add(
                    new UserAnswer
                    {
                        AttemptId = attempt.Id,
                        QuestionId = ans.QuestionId,
                        SelectedOption = ans.SelectedOption,
                        IsCorrect = isCorrect,
                    }
                );
            }

            var toeicScore = await _scoreService.CalculateScoreAsync(
                listeningCorrect,
                readingCorrect
            );

            // Cập nhật điểm chuẩn vào database
            attempt.TotalScore = toeicScore.TotalScore;
            attempt.ListeningScore = toeicScore.ListeningScore;
            attempt.ReadingScore = toeicScore.ReadingScore;

            _efContext.UserAnswers.AddRange(userAnswersEntities);
            await _efContext.SaveChangesAsync();

            // Trả về TotalScore là điểm TOEIC (ví dụ 650), không phải số câu đúng
            return Ok(
                new TestResultResponse
                {
                    AttemptId = attempt.Id,
                    AttemptGuid = attempt.AttemptGuid,
                    TotalScore = toeicScore.TotalScore, // Giờ là điểm 990
                    TotalQuestions = questionsInfo.Count,
                    Message = "Nộp bài thành công!",
                }
            );
        }

        // 4. GET RESULT - Public endpoint (UUID only)
        [HttpGet("results/{attemptGuid:guid}")]
        [Authorize]
        public async Task<IActionResult> GetTestResult(Guid attemptGuid)
        {
            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(userIdStr, out var userId))
                return Unauthorized();

            var cacheKey = ResultCacheKey(userId, attemptGuid);
            var gate = ResultBuildGates.GetOrAdd(attemptGuid.ToString(), _ => new SemaphoreSlim(1, 1));

            await gate.WaitAsync();
            try
            {
                // Double-check inside the gate: a second request that queued behind the first
                // gets the payload straight from the cache instead of re-running the queries.
                var cachedBytes = await _cache.GetAsync(cacheKey);
                if (cachedBytes != null)
                {
                    var cachedResult = JsonSerializer.Deserialize<TestResultDetailDto>(cachedBytes);
                    if (cachedResult != null)
                        return Ok(cachedResult);
                }

                var attempt = await _efContext
                    .TestAttempts
                    .AsNoTracking()
                    .Include(t => t.Test)
                    .FirstOrDefaultAsync(a => a.AttemptGuid == attemptGuid);

                if (attempt == null || attempt.UserId != userId)
                    return NotFound("Không tìm thấy bài làm."); // 404 to prevent enumeration attacks

                var result = await BuildResultDataAsync(attempt);

                await _cache.SetAsync(
                    cacheKey,
                    JsonSerializer.SerializeToUtf8Bytes(result),
                    new DistributedCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
                    }
                );

                return Ok(result);
            }
            finally
            {
                gate.Release();
            }
        }

#if DEBUG
        // Internal endpoint for testing (Development only)
        [HttpGet("internal/results/{id:int}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetTestResultById(int id)
        {
            var attempt = await _efContext
                .TestAttempts.Include(t => t.Test)
                .FirstOrDefaultAsync(a => a.Id == id);
            
            if (attempt == null)
                return NotFound("Không tìm thấy bài làm.");

            var result = await BuildResultDataAsync(attempt);
            return Ok(result);
        }
#endif

        // Shared method to build result data
        private async Task<TestResultDetailDto> BuildResultDataAsync(TestAttempt attempt)
        {
            var canViewExplanation = !attempt.Test.IsExplanationPremiumRequired ||
                                     await IsPremiumUserAsync(attempt.UserId);

            // Only the parts actually chosen for this attempt
            var selectedParts = ParsePartNumbers(attempt.Parts);
            var isFullTest = selectedParts.Count == 0;

            // 1. Groups (passage text, media, cached translations) - loaded ONCE per group.
            //    Previously every question row carried the whole group, so a Part 7 payload
            //    repeated each passage (and its translation) up to 5 times.
            var groupsQuery = _efContext
                .QuestionGroups
                .AsNoTracking()
                .Where(g => g.Part.TestId == attempt.TestId);

            if (!isFullTest)
            {
                groupsQuery = groupsQuery.Where(g =>
                    selectedParts.Contains(g.Part.PartNumber ?? 0));
            }

            var groupRows = await groupsQuery
                .OrderBy(g => g.Part.PartNumber)
                .ThenBy(g => g.Id)
                .Select(g => new
                {
                    g.Id,
                    PartNumber = g.Part.PartNumber ?? 5,
                    PartName = g.Part.Name,
                    g.TextContent,
                    g.ImageUrl,
                    g.AudioUrl,
                    g.Transcript,
                    g.TextContentTranslation,
                    g.TranscriptTranslation,
                })
                .ToListAsync();

            var groupIds = groupRows.Select(g => g.Id).ToList();

            // 2. Questions + answers in their OWN query (no cartesian join against the group text).
            var questionRows = groupIds.Count == 0
                ? new List<QuestionRow>()
                : await _efContext
                    .Questions
                    .AsNoTracking()
                    .Where(q => groupIds.Contains(q.GroupId))
                    .OrderBy(q => q.QuestionNo)
                    .Select(q => new QuestionRow
                    {
                        QuestionId = q.Id,
                        QuestionNo = q.QuestionNo,
                        Content = q.Content,
                        CorrectOption = q.CorrectOption,
                        GroupId = q.GroupId,
                        Answers = q.Answers
                            .OrderBy(a => a.Label)
                            .Select(a => new ResultAnswerDto
                            {
                                Label = a.Label ?? "",
                                Content = a.Content ?? "",
                            })
                            .ToList(),
                    })
                    .ToListAsync();

            // 3. User answers - only the three fields the DTO actually needs.
            var userAnswers = await _efContext
                .UserAnswers
                .AsNoTracking()
                .Where(ua => ua.AttemptId == attempt.Id)
                .Select(ua => new
                {
                    ua.QuestionId,
                    ua.SelectedOption,
                    ua.IsCorrect,
                })
                .ToDictionaryAsync(x => x.QuestionId, x => x);

            var questionsByGroup = questionRows
                .GroupBy(q => q.GroupId)
                .ToDictionary(g => g.Key, g => g.ToList());

            return new TestResultDetailDto
            {
                AttemptId = attempt.Id,
                TimeTaken = attempt.TimeTaken,
                TestId = attempt.TestId,
                TestGuid = attempt.Test.TestGuid,
                TestTitle = attempt.Test.Title,
                IsExplanationPremiumRequired = attempt.Test.IsExplanationPremiumRequired,
                CanViewExplanation = canViewExplanation,
                TotalScore = attempt.TotalScore,
                ListeningScore = attempt.ListeningScore ?? 0,
                ReadingScore = attempt.ReadingScore ?? 0,
                TotalQuestions = questionRows.Count,
                IsFullTest = isFullTest,
                Flags = ParseQuestionIds(attempt.Flags),
                CompletedAt = attempt.CompletedAt,
                Groups = groupRows
                    .Select(g =>
                    {
                        var questions = questionsByGroup.TryGetValue(g.Id, out var rows)
                            ? rows.Select(q =>
                                {
                                    var userAnswer = userAnswers.TryGetValue(q.QuestionId, out var ua)
                                        ? ua
                                        : null;

                                    return new ResultQuestionDto
                                    {
                                        QuestionId = q.QuestionId,
                                        QuestionNo = q.QuestionNo,
                                        Content = q.Content ?? "",
                                        UserSelected = userAnswer?.SelectedOption ?? "",
                                        CorrectOption = q.CorrectOption ?? "",
                                        IsCorrect = userAnswer?.IsCorrect ?? false,
                                        ExplanationLocked = !canViewExplanation,
                                        GroupId = g.Id,
                                        Answers = q.Answers,
                                    };
                                })
                                .ToList()
                            : new List<ResultQuestionDto>();

                        return new ResultGroupDto
                        {
                            GroupId = g.Id,
                            PartNumber = g.PartNumber,
                            PartName = g.PartName,
                            GroupContent = g.TextContent,
                            ImageUrl = g.ImageUrl,
                            AudioUrl = g.AudioUrl,
                            Transcript = g.Transcript,
                            GroupContentTranslation = g.TextContentTranslation,
                            TranscriptTranslation = g.TranscriptTranslation,
                            Questions = questions,
                        };
                    })
                    .ToList(),
            };
        }

        private sealed class QuestionRow
        {
            public int QuestionId { get; set; }
            public int QuestionNo { get; set; }
            public string? Content { get; set; }
            public string? CorrectOption { get; set; }
            public int GroupId { get; set; }
            public List<ResultAnswerDto> Answers { get; set; } = new();
        }

        [HttpPost("{testId}/generate-explanations")]
        public async Task<IActionResult> GenerateExplanations(int testId)
        {
            // 1. Lấy các câu hỏi thuộc đề thi này mà CHƯA có giải thích
            var questions = await _efContext
                .Questions.Include(q => q.Group)
                    .ThenInclude(g => g.Part)
                .Include(q => q.Answers)
                .Where(q =>
                    q.Group.Part.TestId == testId
                    && (q.ShortExplanation == null || q.FullExplanation == null)
                )
                .ToListAsync();

            if (!questions.Any())
                return Ok("Tuyệt vời! Tất cả câu hỏi trong đề này đã có giải thích rồi.");

            int count = 0;
            foreach (var q in questions)
            {
                // 2. Gọi AI
                var (shortExp, fullExp) = await _aiService.GenerateExplanationAsync(
                    q,
                    q.Answers.ToList()
                );

                // 3. Lưu vào Database
                q.ShortExplanation = shortExp;
                q.FullExplanation = fullExp;
                count++;
                await _efContext.SaveChangesAsync();

                await Task.Delay(2000); // Nghỉ 2 giây giữa mỗi câu
            }

            return Ok(
                new
                {
                    Message = $"Đã cập nhật giải thích thành công cho {count} câu hỏi!",
                    TotalUpdated = count,
                }
            );
        }

        // Tra loi tung cau hoi
        [HttpPost("explain-question/{questionId}")]
        public async Task<IActionResult> ExplainOneQuestion(int questionId)
        {
            // 1. Lấy câu hỏi và đáp án từ DB
            var question = await _efContext
                .Questions.Include(q => q.Answers)
                .Include(q => q.Group) // Lấy Group để phòng trường hợp cần Transcript
                    .ThenInclude(g => g.Part) // ✅ Cần để lấy PartNumber cho AI
                .FirstOrDefaultAsync(q => q.Id == questionId);

            if (question == null)
                return NotFound("Không tìm thấy câu hỏi");

            // 2. Kiểm tra xem đã có giải thích chưa? (Nếu có rồi thì trả về luôn, đỡ tốn tiền AI)
            var isExplanationPremiumRequired = await _efContext.Tests
                .Where(t => t.Id == question.Group.Part.TestId)
                .Select(t => t.IsExplanationPremiumRequired)
                .FirstOrDefaultAsync();
            var canViewExplanation = !isExplanationPremiumRequired ||
                                     await IsPremiumUserAsync(GetUserIdOrNull());

            if (!canViewExplanation)
            {
                return StatusCode(403, new
                {
                    error = "Premium required",
                    explanationLocked = true,
                    message = "Giải thích này chỉ dành cho tài khoản Premium"
                });
            }

            if (!string.IsNullOrEmpty(question.FullExplanation))
            {
                return Ok(
                    new
                    {
                        shortExplanation = question.ShortExplanation,
                        fullExplanation = question.FullExplanation,
                    }
                );
            }

            // 3. Nếu chưa có, gọi AI tạo mới
            try
            {
                var (shortExp, fullExp) = await _aiService.GenerateExplanationAsync(
                    question,
                    question.Answers.ToList()
                );

                // 4. Lưu vào Database (Để người sau vào xem không phải chờ nữa)
                question.ShortExplanation = shortExp;
                question.FullExplanation = fullExp;
                await _efContext.SaveChangesAsync();

                return Ok(new { shortExplanation = shortExp, fullExplanation = fullExp });
            }
            catch (Exception ex)
            {
                return StatusCode(500, "Lỗi khi gọi AI: " + ex.Message);
            }
        }

        // Admin: tạo lại giải thích cho 1 câu (bỏ qua cache)
        [HttpPost("admin/explain-question/{questionId:int}/regenerate")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> RegenerateExplanation(int questionId)
        {
            var question = await _efContext
                .Questions.Include(q => q.Answers)
                .Include(q => q.Group)
                    .ThenInclude(g => g.Part)
                .FirstOrDefaultAsync(q => q.Id == questionId);

            if (question == null)
                return NotFound("Không tìm thấy câu hỏi");

            try
            {
                var (shortExp, fullExp) = await _aiService.GenerateExplanationAsync(
                    question,
                    question.Answers.ToList()
                );

                question.ShortExplanation = shortExp;
                question.FullExplanation = fullExp;
                await _efContext.SaveChangesAsync();

                return Ok(new { shortExplanation = shortExp, fullExplanation = fullExp });
            }
            catch (Exception ex)
            {
                return StatusCode(500, "Lỗi khi gọi AI: " + ex.Message);
            }
        }

        // Dịch đoạn văn (Part 6 / Part 7) hoặc Transcript (Part 3/4) và lưu vào DB
        [HttpPost("translate-passage")]
        public async Task<IActionResult> TranslatePassage([FromBody] TranslatePassageRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Passage))
                return BadRequest(new { message = "Passage không được để trống." });

            try
            {
                var translation = await _aiService.TranslatePassageAsync(request.Passage, request.PartNumber ?? 7);

                // Nếu client gửi groupId và type thì lưu ngay vào DB
                if (request.GroupId.HasValue && !string.IsNullOrEmpty(request.Type))
                {
                    var group = await _efContext.QuestionGroups.FindAsync(request.GroupId.Value);
                    if (group != null)
                    {
                        if (request.Type == "content")
                            group.TextContentTranslation = translation;
                        else if (request.Type == "transcript")
                            group.TranscriptTranslation = translation;

                        await _efContext.SaveChangesAsync();

                        // The cached result payload embeds these translations -> drop the old ones.
                        InvalidateResultCache();
                    }
                }

                return Ok(new { translation });
            }
            catch (Exception ex)
            {
                return StatusCode(500, "Lỗi dịch đoạn văn: " + ex.Message);
            }
        }

        // 5. GET HISTORY - Lịch sử làm bài của user
        [HttpGet("history")]
        [Authorize]
        public async Task<IActionResult> GetUserHistory()
        {
            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdStr == null)
                return Unauthorized();
            var userId = int.Parse(userIdStr);

            var attempts = await _efContext
                .TestAttempts
                .AsNoTracking()
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.CompletedAt)
                .Select(a => new
                {
                    a.Id,
                    a.AttemptGuid,
                    a.TestId,
                    TestTitle = a.Test.Title,
                    TestTotalQuestions = a.Test.TotalQuestions,
                    a.TotalScore,
                    CorrectAnswers = a.UserAnswers.Count(ua => ua.IsCorrect),
                    a.ListeningScore,
                    a.ReadingScore,
                    a.StartedAt,
                    a.CompletedAt,
                    a.Status,
                    a.Parts,
                })
                .ToListAsync();

            // Question count per (test, part) so a Part-5-only attempt shows x/30 instead of x/200
            var testIds = attempts.Select(a => a.TestId).Distinct().ToList();
            var partCounts = await _efContext.Questions
                .AsNoTracking()
                .Where(q => q.Group.Part.PartNumber != null && testIds.Contains(q.Group.Part.TestId))
                .GroupBy(q => new { q.Group.Part.TestId, q.Group.Part.PartNumber })
                .Select(g => new { g.Key.TestId, g.Key.PartNumber, Count = g.Count() })
                .ToListAsync();

            var countsByTest = partCounts
                .GroupBy(x => x.TestId)
                .ToDictionary(
                    g => g.Key,
                    g => g.Where(x => x.PartNumber.HasValue)
                          .ToDictionary(x => x.PartNumber!.Value, x => x.Count)
                );

            int ResolveTotalQuestions(int testId, string? parts, int? testTotalQuestions)
            {
                if (countsByTest.TryGetValue(testId, out var byPart) && byPart.Count > 0)
                {
                    var selectedParts = ParsePartNumbers(parts);
                    return selectedParts.Count == 0
                        ? byPart.Values.Sum()
                        : selectedParts.Where(p => byPart.ContainsKey(p)).Sum(p => byPart[p]);
                }

                return testTotalQuestions ?? 200;
            }

            var history = attempts.Select(a => new HistoryItemDto
            {
                AttemptId = a.Id,
                AttemptGuid = a.AttemptGuid,
                TestId = a.TestId,
                TestTitle = a.TestTitle,
                TotalScore = a.TotalScore,
                TotalQuestions = ResolveTotalQuestions(a.TestId, a.Parts, a.TestTotalQuestions),
                CorrectAnswers = a.CorrectAnswers,
                ListeningScore = a.ListeningScore,
                ReadingScore = a.ReadingScore,
                StartedAt = a.StartedAt,
                CompletedAt = a.CompletedAt,
                Status = a.Status ?? "COMPLETED",
            }).ToList();

            return Ok(new { success = true, data = history });
        }

        // 5b. DELETE ONE HISTORY ITEM - Xóa một bài làm khỏi lịch sử
        [HttpDelete("history/{attemptGuid:guid}")]
        [Authorize]
        public async Task<IActionResult> DeleteHistoryItem(Guid attemptGuid)
        {
            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdStr == null || !int.TryParse(userIdStr, out var userId))
                return Unauthorized();

            var attempt = await _efContext.TestAttempts
                .FirstOrDefaultAsync(a => a.AttemptGuid == attemptGuid && a.UserId == userId);

            if (attempt == null)
                return NotFound(new { message = "Không tìm thấy bài làm." });

            var answers = await _efContext.UserAnswers
                .Where(ua => ua.AttemptId == attempt.Id)
                .ToListAsync();

            if (answers.Count > 0)
            {
                var answerIds = answers.Select(ua => ua.Id).ToList();

                // ReviewFeedbacks references UserAnswers with NO ACTION - delete them first
                var feedbacks = await _efContext.ReviewFeedbacks
                    .Where(rf => answerIds.Contains(rf.UserAnswerId))
                    .ToListAsync();
                _efContext.ReviewFeedbacks.RemoveRange(feedbacks);

                _efContext.UserAnswers.RemoveRange(answers);
            }

            _efContext.TestAttempts.Remove(attempt);
            await _efContext.SaveChangesAsync();

            return Ok(new { success = true });
        }

        [HttpGet("questions/groups")]
        // [Authorize(Roles = "Admin")] // Nên bật bảo mật nếu cần
        public async Task<IActionResult> GetQuestionGroups(
            [FromQuery] int testId,
            [FromQuery] int partNumber
        )
        {
            var groups = await _efContext
                .QuestionGroups // Sửa _context thành _efContext cho khớp biến của bạn
                .Include(g => g.Questions)
                .Where(g => g.Part.TestId == testId && g.Part.PartNumber == partNumber)
                .Select(g => new
                {
                    g.Id,
                    g.Transcript,
                    g.AudioUrl,
                    // Đếm số câu hỏi con để hiển thị frontend cho đẹp
                    Questions = g
                        .Questions.Select(q => new { q.Id, q.QuestionNo })
                        .OrderBy(q => q.QuestionNo)
                        .ToList(),
                })
                .OrderBy(g => g.Id)
                .ToListAsync();

            return Ok(groups);
        }

    }
}

// DTO for History
public class HistoryItemDto
{
    public int AttemptId { get; set; }
    public Guid AttemptGuid { get; set; }
    public int TestId { get; set; }
    public string TestTitle { get; set; } = "";
    public int TotalScore { get; set; }
    public int TotalQuestions { get; set; }
    public int CorrectAnswers { get; set; }
    public int? ListeningScore { get; set; }
    public int? ReadingScore { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime CompletedAt { get; set; }
    public string Status { get; set; } = "COMPLETED";
}

public class TranslatePassageRequest
{
    public string Passage { get; set; } = "";
    public int? GroupId { get; set; }   // ID of the QuestionGroup to save the translation to
    public string? Type { get; set; }   // "content" (Part 6/7) or "transcript" (Part 3/4)
    public int? PartNumber { get; set; } // Part number to select correct AI prompt (6 or 7)
}
