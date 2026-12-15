import type {Answer} from "./common";

// --------------------------------------------
export interface ResultQuestion {
  questionId: number;
  questionNo: number;
  content: string;
  userSelected: string;
  correctOption: string;
  isCorrect: boolean;
  // Explanations are fetched on demand (POST /tests/explain-question/{id})
  shortExplanation?: string | null;
  fullExplanation?: string | null;
  explanationLocked?: boolean;
  groupId: number | null;
  answers: Answer[];
  // Group-level fields are attached client-side after normalising `groups`
  groupContent?: string | null;
  partNumber?: number;
  partName?: string | null;
  imageUrl?: string | null;
  audioUrl?: string | null;
  transcript?: string | null;
  groupContentTranslation?: string | null;
  transcriptTranslation?: string | null;
}

// Wire format from GET /tests/results/{attemptGuid}: group data is sent ONCE per group.
export interface ResultGroupQuestion {
  questionId: number;
  questionNo: number;
  content: string;
  userSelected: string;
  correctOption: string;
  isCorrect: boolean;
  explanationLocked?: boolean;
  groupId: number | null;
  answers: Answer[];
}

export interface ResultGroup {
  groupId: number;
  partNumber: number;
  partName: string | null;
  groupContent: string | null;
  imageUrl: string | null;
  audioUrl: string | null;
  transcript: string | null;
  groupContentTranslation: string | null;
  transcriptTranslation: string | null;
  questions: ResultGroupQuestion[];
}

export interface ResultDetail {
  timeLeft?: number; // Thời gian còn lại khi nộp bài (giây)
  duration?: number; // Tổng thời gian quy định (phút)
  timeTaken?: number;
  attemptId: number;
  testId: number;
  testGuid?: string;
  testTitle: string;
  totalScore: number;
  totalQuestions: number;
  listeningScore?: number; // Điểm Listening (5-495)
  readingScore?: number; // Điểm Reading (5-495)
  isFullTest?: boolean; // false = user chỉ chọn một số Part, điểm quy đổi 990 không có ý nghĩa
  flags?: number[]; // ID các câu đã đánh dấu "làm sau" trong lượt làm bài này
  completedAt: string;
  groups?: ResultGroup[]; // Raw API shape (group data once)
  questions: ResultQuestion[]; // Flattened client-side from `groups`
}

export interface GroupedResult {
  groupId: number;
  groupContent: string | null;
  imageUrl?: string | null;
  questions: ResultQuestion[];
}
