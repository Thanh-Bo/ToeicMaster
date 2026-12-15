// GRAMMAR TYPES
// ==========================================

export enum GrammarStatus {
  New = 0,        // Chưa học
  Learning = 1,   // Đang học
  Mastered = 3,   // Đã thuộc
}

export interface GrammarExample {
  id: number;
  grammarId: number;
  sentence: string;
  translation?: string;
  context?: string;
  audioUrl?: string;
}

export interface Grammar {
  id: number;
  topicId: number;
  ruleName: string;
  structure?: string; // e.g., "Subject + have/has + V3"
  meaning: string;
  example?: string;
  exampleTranslation?: string;
  audioUrl?: string;
  imageUrl?: string;
  commonMistakes?: string;
  difficulty: number; // 1-5
  isQuestionsPremiumRequired?: boolean;
  negativeExample?: string; // What NOT to do
  negativeExampleTranslation?: string; // Vietnamese translation of negative example
  testTip?: string; // TOEIC test strategy/tip
  frequency?: number; // 1-10 scale for importance in TOEIC
  relatedRuleIds?: string; // JSON string: "[1,5,12]"
  topicTitle?: string;
  level?: number; // SRS Level (0-5)
  nextReviewAt?: string | Date;
  grammarExamples: GrammarExample[];
  status?: GrammarStatus;
  isBookmarked?: boolean;
}

export interface GrammarTopic {
  id: number;
  topicGuid: string; // UUID for public URLs
  title: string;
  description?: string;
  imageUrl?: string;
  level: string; // "TOEIC 150-300", "Intermediate"
  levelRange: string;
  category: string; // "Tenses", "Clauses", "Prepositions"
  totalRules: number;
  learnedRules: number;
  currentLevel: number; // 0-5
  nextReviewAt?: string;
  canReviewNow: boolean;
  timeUntilReady: string; // "2d 3h"
  ruleCounts: Record<number, number>; // { 0: 5, 1: 3, 2: 2 }
  groupId?: number; // Optional group ID for navigation
  groupGuid?: string; // UUID for group navigation
}

export interface QuestionGrammarAnswer {
  id: number;
  questionGrammarId: number;
  label: string; // A, B, C, D
  content: string;
  isCorrect: boolean;
}

export interface QuestionGrammar {
  id: number;
  topicId: number;
  ruleId: number; // Link to Grammar Rule
  grammarId?: number; // Link to Grammar (Layer 3) - optional for backward compatibility
  questionNo: number;
  content: string; // Question with blank
  correctOption: string; // A, B, C, D
  shortExplanation?: string;
  longExplanation?: string;
  mode?: string; // easy, medium, hard
  explanationLocked?: boolean;
  answers: QuestionGrammarAnswer[];
}

export interface UserGrammarProgress {
  id: number;
  userId: number;
  grammarId: number;
  status: GrammarStatus;
  correctStreak: number;
  reviewCount: number;
  nextReviewAt?: string | Date;
  lastReviewedAt?: string | Date;
  level: number; // 0-5
  createdAt: string;
  grammar?: Grammar;
}

export interface GrammarTestAnswerRequest {
  grammarId: number;
  isCorrect: boolean;
}

export interface GrammarTestResult {
  score: number;
  correctCount: number;
  totalCount: number;
  message: string;
}