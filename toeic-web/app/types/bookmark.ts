export interface BookmarkItem {
  sourceTestName?: string;
  id: number;
  questionId: number;
  note: string | null;
  createdAt: string;
  question: {
    id: number;
    groupId: number;
    questionNo: number;
    content: string;
    audioUrl?: string;
    imageUrl?: string;
    textContent: string ;
    correctOption: string;
    partNumber: number;
    partName: string;
    answers: { label: string; content: string }[];
  };
  group?: {
    id: number;
    textContent: string | null;
    imageUrl: string | null;
    audioUrl: string | null;
  };
}