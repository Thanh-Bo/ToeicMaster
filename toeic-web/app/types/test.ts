import type {Answer} from "./common";


export interface Question {
  id: number;
  questionNo: number;
  imageUrl: string | null;
  audioUrl: string | null;
  content: string;
  answers: Answer[];
  explanation: string;
  correctOption: string;
}

export interface Group {
  id: number;
  textContent: string | null;
  imageUrl: string | null;
  audioUrl: string | null;
  questions: Question[];
  hasAudio: boolean;
  transcript: string | null;
}

export interface Part {
  id: number;
  name: string;
  groups: Group[];
}

export interface TestDetail {
  id: number;
  title: string;
  duration?: number;
  parts: Part[];
}
export interface GenerateAudioResponse {
  message: string;
  url: string;
}

export interface TestSummary {
  id: number;
  testGuid: string;
  title: string;
  slug?: string;
  type?: string;
  duration: number;
  totalQuestions: number;
  totalParticipants?: number;
  completed?: boolean;
  isExplanationPremiumRequired?: boolean;
  canViewExplanation?: boolean;
  createdAt?: string;
}