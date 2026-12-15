"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { useParams, useRouter } from "next/navigation";
import { testService } from "@/app/services/testService";
import { CommentSection } from "@/app/components/comments/CommentSection";
import Link from "next/link";
import { ArrowLeft, Clock, CheckSquare, Square, Check, Headphones, BookOpen } from "lucide-react";
import toast from "react-hot-toast";
import { PageHeader } from "@/app/components";

const PARTS = [
  { id: 1, name: "Part 1: Photographs" },
  { id: 2, name: "Part 2: Question-Response" },
  { id: 3, name: "Part 3: Conversations" },
  { id: 4, name: "Part 4: Talks" },
  { id: 5, name: "Part 5: Incomplete Sentences" },
  { id: 6, name: "Part 6: Text Completion" },
  { id: 7, name: "Part 7: Reading Comprehension" },
];

const PART_METADATA: Record<number, { type: 'listening' | 'reading', icon: any, label: string }> = {
  1: { type: 'listening', icon: Headphones, label: "Listening" },
  2: { type: 'listening', icon: Headphones, label: "Listening" },
  3: { type: 'listening', icon: Headphones, label: "Listening" },
  4: { type: 'listening', icon: Headphones, label: "Listening" },
  5: { type: 'reading', icon: BookOpen, label: "Reading" },
  6: { type: 'reading', icon: BookOpen, label: "Reading" },
  7: { type: 'reading', icon: BookOpen, label: "Reading" },
};

const DURATIONS = [
  { label: "Mặc định (120 phút)", value: 120 },
  { label: "60 phút", value: 60 },
  { label: "30 phút", value: 30 },  
  { label: "10 phút", value: 10 },
  { label: "Không giới hạn", value: 0 },
];

type PartOption = { id: number; name: string; questionCount?: number };

interface TestPartInfo {
  partNumber: number;
  name: string | null;
  questionCount: number;
}

interface TestInfo {
  id: number;
  testGuid: string;
  title: string;
  duration: number;
  totalQuestions: number;
  parts: TestPartInfo[];
}

export default function TestOverviewPage() {
  const params = useParams();
  const router = useRouter();
  const testId = params.id as string;

  const [testInfo, setTestInfo] = useState<TestInfo | null>(null);
  const [selectedParts, setSelectedParts] = useState<number[]>([
    1, 2, 3, 4, 5, 6, 7,
  ]);
  const [duration, setDuration] = useState<number>(120);
  const [customMode, setCustomMode] = useState(false);
  const [customMinutes, setCustomMinutes] = useState("45");
  const [titleLoading, setTitleLoading] = useState(true);
  const [startError, setStartError] = useState<string | null>(null);
  // Người dùng đã tự bấm chọn Part chưa? (tránh ghi đè lựa chọn của họ)
  const userTouchedParts = useRef(false);

  // Chỉ tải metadata (1 dòng + vài dòng đếm câu), KHÔNG tải câu hỏi.
  // Trước đây trang này gọi /full (cả đề, join ~800 dòng) chỉ để lấy title.
  useEffect(() => {
    let cancelled = false;
    testService
      .getTestInfo(testId)
      .then((res) => {
        if (cancelled) return;
        const info: TestInfo = res.data;
        setTestInfo(info);
        // Chọn sẵn đúng các Part có thật trong đề
        if (!userTouchedParts.current && info?.parts?.length) {
          setSelectedParts(info.parts.map((p) => p.partNumber));
        }
      })
      .catch((error) => {
        console.error("Lỗi tải thông tin đề thi:", error);
        if (!cancelled) toast.error("Không tải được thông tin đề thi.");
      })
      .finally(() => {
        if (!cancelled) setTitleLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [testId]);

  // Danh sách Part hiển thị: ưu tiên dữ liệu thật từ DB, fallback về hằng số PARTS
  const partOptions: PartOption[] = useMemo(() => {
    const fromDb = (testInfo?.parts ?? [])
      .filter((p) => p.partNumber >= 1 && p.partNumber <= 7)
      .sort((a, b) => a.partNumber - b.partNumber);

    if (fromDb.length > 0) {
      return fromDb.map((p) => ({
        id: p.partNumber,
        name: p.name
          ? /^part\b/i.test(p.name)
            ? p.name
            : `Part ${p.partNumber}: ${p.name}`
          : `Part ${p.partNumber}`,
        questionCount: p.questionCount,
      }));
    }
    return PARTS.map((p) => ({ id: p.id, name: p.name }));
  }, [testInfo]);

  const totalQuestionCount =
    testInfo?.totalQuestions ||
    partOptions.reduce((sum, p) => sum + (p.questionCount ?? 0), 0);

  // Suy ra từ selectedParts thay vì giữ state riêng -> tránh lệch trạng thái
  const allSelected =
    partOptions.length > 0 && selectedParts.length === partOptions.length;

  const togglePart = (id: number) => {
    userTouchedParts.current = true;
    setSelectedParts((prev) =>
      prev.includes(id) ? prev.filter((p) => p !== id) : [...prev, id],
    );
    if (startError) setStartError(null);
  };

  const handleToggleAll = () => {
    userTouchedParts.current = true;
    setSelectedParts(allSelected ? [] : partOptions.map((part) => part.id));
    if (startError) setStartError(null);
  };

  const handleStart = () => {
    if (selectedParts.length === 0) {
      const message = "Vui lòng chọn ít nhất một Part để luyện tập!";
      setStartError(message);
      toast.error(message);
      return;
    }

    let finalDuration = duration;
    if (customMode) {
      const minutes = Number(customMinutes);
      if (!Number.isFinite(minutes) || minutes < 1 || minutes > 600) {
        const message = "Thời gian tùy chỉnh phải từ 1 đến 600 phút.";
        setStartError(message);
        toast.error(message);
        return;
      }
      finalDuration = Math.floor(minutes);
    }

    const partsParam = selectedParts.sort().join(",");
    router.push(
      `/tests/${testId}/start?parts=${partsParam}&duration=${finalDuration}`,
    );
  };

  return (
    <div className="min-h-screen bg-slate-50 dark:bg-zinc-950">
      <PageHeader />
      <div className="max-w-3xl mx-auto space-y-4 px-4 py-4 sm:py-6">
        {/* Header Card */}
        <div className="bg-white dark:bg-zinc-900 border border-slate-100 dark:border-zinc-800/80 rounded-2xl overflow-hidden shadow-[0_4px_20px_rgb(0,0,0,0.02)] dark:shadow-[0_4px_20px_rgb(0,0,0,0.15)]">
          {/* Top bar */}
          <div className="px-5 py-4 sm:px-6 sm:pt-5 sm:pb-4 border-b border-gray-100 dark:border-zinc-800/50">
            <Link
              href="/practice"
              className="inline-flex items-center gap-1.5 text-xs text-zinc-400 dark:text-zinc-500 hover:text-blue-600 dark:hover:text-blue-400 font-bold uppercase tracking-wider transition mb-2.5"
            >
              <ArrowLeft className="w-3.5 h-3.5" />
              Quay lại danh sách đề
            </Link>
            <h1 className="text-xl sm:text-2xl font-black text-gray-900 dark:text-white tracking-tight">
              {testInfo?.title ? (
                testInfo.title
              ) : titleLoading ? (
                <span className="inline-block h-6 w-64 max-w-full align-middle rounded bg-gray-200 dark:bg-zinc-800 animate-pulse" />
              ) : (
                "Đề thi"
              )}
            </h1>
            <div className="flex flex-wrap gap-2 mt-2.5">
              <span className="inline-flex items-center px-2.5 py-0.5 rounded-full text-[11px] font-semibold bg-blue-50 dark:bg-blue-950/30 text-blue-600 dark:text-blue-400 border border-blue-100/50 dark:border-blue-900/30">
                {totalQuestionCount > 0 ? `${totalQuestionCount} câu hỏi` : "…"}
              </span>
              <span className="inline-flex items-center px-2.5 py-0.5 rounded-full text-[11px] font-semibold bg-emerald-50 dark:bg-emerald-950/30 text-emerald-600 dark:text-emerald-400 border border-emerald-100/50 dark:border-emerald-900/30">
                {partOptions.length} Parts
              </span>
            </div>
          </div>

          <div className="p-5 sm:p-6 space-y-5 sm:space-y-6">
            {/* Chọn Parts */}
            <div>
              <div className="flex justify-between items-center mb-2.5">
                <h3 className="text-sm sm:text-base font-bold text-gray-900 dark:text-white">
                  Chọn phần luyện tập
                </h3>
                <button
                  onClick={handleToggleAll}
                  className="inline-flex items-center gap-1.5 text-xs text-zinc-500 dark:text-zinc-400 hover:text-blue-600 dark:hover:text-blue-400 font-bold transition"
                >
                  {allSelected ? (
                    <>
                      <Square className="w-3.5 h-3.5" /> Bỏ chọn tất cả
                    </>
                  ) : (
                    <>
                      <CheckSquare className="w-3.5 h-3.5" /> Chọn tất cả
                    </>
                  )}
                </button>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 gap-2">
                {partOptions.map((part) => {
                  const checked = selectedParts.includes(part.id);
                  const meta =
                    PART_METADATA[part.id] ??
                    ({ type: "reading", icon: BookOpen, label: "Reading" } as const);
                  const IconComponent = meta.icon;
                  return (
                    <label
                      key={part.id}
                      className={`group flex items-center justify-between gap-2.5 p-2.5 sm:p-3 rounded-xl border cursor-pointer transition-all duration-200 active:scale-[0.99] ${
                        checked
                          ? "border-blue-500 bg-blue-50/40 dark:bg-blue-950/20 text-blue-900 dark:text-blue-100"
                          : "border-gray-200/80 dark:border-zinc-800/80 bg-white dark:bg-zinc-900/40 text-gray-700 dark:text-gray-400 hover:border-gray-300 dark:hover:border-zinc-700 hover:bg-gray-50/50 dark:hover:bg-zinc-900/70"
                      }`}
                    >
                      <input
                        type="checkbox"
                        checked={checked}
                        onChange={() => togglePart(part.id)}
                        className="hidden"
                      />
                      <div className="flex items-center gap-2.5">
                        <span
                          className={`w-4.5 h-4.5 rounded flex items-center justify-center flex-shrink-0 transition-all duration-200 ${
                            checked
                              ? "bg-blue-600 text-white"
                              : "border-2 border-gray-300 dark:border-zinc-700 bg-white dark:bg-zinc-900 group-hover:border-gray-400"
                          }`}
                        >
                          {checked && (
                            <Check
                              className="w-3 h-3 stroke-[3] text-white"
                            />
                          )}
                        </span>
                        <div className="flex flex-col">
                          <span className="text-xs sm:text-sm font-bold tracking-tight">{part.name}</span>
                          <span className="text-[9px] font-semibold text-gray-400 dark:text-gray-500 flex items-center gap-1 mt-0.5 uppercase tracking-wider">
                            <IconComponent className="w-3 h-3 flex-shrink-0" />
                            {meta.label}
                          </span>
                        </div>
                      </div>
                    </label>
                  );
                })}
              </div>
            </div>

            {/* Chọn Thời gian */}
            <div>
              <h3 className="text-sm sm:text-base font-bold text-gray-900 dark:text-white mb-2.5 flex items-center gap-2">
                <Clock className="w-4 h-4 text-blue-500" />
                Giới hạn thời gian
              </h3>
              <div className="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-6 gap-2">
                {DURATIONS.map((d) => {
                  const active = !customMode && duration === d.value;
                  return (
                    <button
                      key={d.value}
                      type="button"
                      onClick={() => {
                        setCustomMode(false);
                        setDuration(d.value);
                      }}
                      className={`py-2 px-3 rounded-xl border text-xs sm:text-sm font-bold transition-all duration-200 active:scale-[0.97] ${
                        active
                          ? "bg-blue-600 text-white border-blue-600 shadow-sm"
                          : "border-gray-200 dark:border-zinc-800 bg-white dark:bg-zinc-900 text-gray-600 dark:text-gray-400 hover:border-gray-300 dark:hover:border-zinc-700 hover:bg-gray-50/50 dark:hover:bg-zinc-900/60"
                      }`}
                    >
                      {d.label}
                    </button>
                  );
                })}

                <button
                  type="button"
                  onClick={() => {
                    setCustomMode(true);
                    const n = Number(customMinutes);
                    if (Number.isFinite(n) && n >= 1 && n <= 600) {
                      setDuration(Math.floor(n));
                    }
                  }}
                  className={`py-2 px-3 rounded-xl border text-xs sm:text-sm font-bold transition-all duration-200 active:scale-[0.97] ${
                    customMode
                      ? "bg-blue-600 text-white border-blue-600 shadow-sm"
                      : "border-gray-200 dark:border-zinc-800 bg-white dark:bg-zinc-900 text-gray-600 dark:text-gray-400 hover:border-gray-300 dark:hover:border-zinc-700 hover:bg-gray-50/50 dark:hover:bg-zinc-900/60"
                  }`}
                >
                  Tùy chỉnh
                </button>
              </div>

              {customMode && (
                <div className="mt-2.5 flex items-center gap-2">
                  <input
                    type="number"
                    min={1}
                    max={600}
                    inputMode="numeric"
                    value={customMinutes}
                    onChange={(e) => {
                      const v = e.target.value;
                      setCustomMinutes(v);
                      const n = Number(v);
                      if (Number.isFinite(n) && n >= 1 && n <= 600) {
                        setDuration(Math.floor(n));
                      }
                    }}
                    onBlur={() => {
                      const n = Number(customMinutes);
                      if (!Number.isFinite(n) || n < 1) {
                        setCustomMinutes("45");
                        setDuration(45);
                      } else if (n > 600) {
                        setCustomMinutes("600");
                        setDuration(600);
                      }
                    }}
                    placeholder="Nhập số phút"
                    className="w-36 rounded-xl border border-gray-200 dark:border-zinc-800 bg-white dark:bg-zinc-900 px-3 py-2 text-sm font-bold text-gray-900 dark:text-white outline-none focus:border-blue-500 focus:ring-2 focus:ring-blue-500/30"
                  />
                  <span className="text-xs font-semibold text-gray-500 dark:text-gray-400">
                    phút (1 – 600)
                  </span>
                </div>
              )}
            </div>

            {/* Start Button */}
            <button
              onClick={handleStart}
              className="w-full bg-blue-600 hover:bg-blue-700 dark:bg-blue-500 dark:hover:bg-blue-600 text-white font-bold py-3 rounded-xl text-sm transition-all duration-200 shadow-md shadow-blue-600/10 hover:shadow-lg hover:shadow-blue-600/20 active:scale-[0.99] tracking-wider uppercase"
            >
              Bắt đầu làm bài
            </button>

            {/* Thông báo lỗi khi chưa chọn Part */}
            {startError && (
              <p className="text-xs font-bold text-red-600 dark:text-red-400 text-center mt-2">
                {startError}
              </p>
            )}
          </div>
        </div>

        {/* Comment Section */}
        {/* <div>
          <h3 className="text-lg font-bold text-gray-900 dark:text-white mb-4">
            Thảo luận về đề thi
          </h3>
          <div className="border border-gray-200 dark:border-zinc-700 rounded-2xl p-6">
            {testInfo !== null ? (
              <CommentSection testId={testInfo.id} />
            ) : null}
          </div>
        </div> */}
      </div>
    </div>
  );
}
