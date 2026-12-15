namespace ToeicMaster.API.Models.Exam
{

    public class TestResultDetailDto
    {
        public int TimeTaken { get; set; }
        public int AttemptId { get; set; }
        public int TestId { get; set; }
        public Guid TestGuid { get; set; }
        public string TestTitle { get; set; }
        public bool IsExplanationPremiumRequired { get; set; }
        public bool CanViewExplanation { get; set; }
        public int TotalScore { get; set; }
        public int ListeningScore { get; set; } // Điểm Listening (5-495)
        public int ReadingScore { get; set; } // Điểm Reading (5-495)
        public int TotalQuestions { get; set; }

        /// <summary>
        /// True when the attempt covers the whole test. When false, the scaled
        /// TOEIC scores are not meaningful and the UI should show raw counts.
        /// </summary>
        public bool IsFullTest { get; set; }

        /// <summary>
        /// Question IDs the user flagged for later review during this attempt.
        /// </summary>
        public List<int> Flags { get; set; } = new();

        public DateTime CompletedAt { get; set; }

        /// <summary>
        /// Group-level data (passage text, media, cached translations) is sent ONCE per group
        /// instead of being repeated on every question. Questions reference their group via GroupId.
        /// This keeps a Part 7 result payload small (54 questions would otherwise duplicate each
        /// passage + translation up to 5 times).
        /// </summary>
        public List<ResultGroupDto> Groups { get; set; } = new();
    }

    public class ResultGroupDto
    {
        public int GroupId { get; set; }
        public int PartNumber { get; set; }
        public string? PartName { get; set; }
        public string? GroupContent { get; set; }
        public string? ImageUrl { get; set; }
        public string? AudioUrl { get; set; }
        public string? Transcript { get; set; }
        public string? GroupContentTranslation { get; set; } // Cached translation of GroupContent
        public string? TranscriptTranslation { get; set; }   // Cached translation of Transcript
        public List<ResultQuestionDto> Questions { get; set; } = new();
    }

    public class ResultQuestionDto
    {
        public int QuestionId { get; set; }
        public int QuestionNo { get; set; }
        public string Content { get; set; } = string.Empty;
        public string UserSelected { get; set; } = string.Empty; // Đáp án user chọn (VD: "A")
        public string CorrectOption { get; set; } = string.Empty; // Đáp án đúng (VD: "B")
        public bool IsCorrect { get; set; }

        // Explanations are NOT included in the list payload anymore (they are multi-KB HTML blobs).
        // The client fetches them on demand via POST /tests/explain-question/{id}.
        public bool ExplanationLocked { get; set; }
        public List<ResultAnswerDto> Answers { get; set; } = new();
        public int? GroupId { get; set; }
    }

    public class ResultAnswerDto
    {
        public string Label { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
    }
}
