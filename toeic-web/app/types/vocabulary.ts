 // VOCABULARY TYPES
  // ==========================================

// 1. Enum trạng thái (Giữ nguyên hoặc mapping lại theo UI mới)
export enum VocabularyStatus {
  New = 0,        // Chưa học (Màu trắng)
  Learning = 1,   // Đang học / Hay quên (Màu vàng/cam)
  Review = 2,     // Cần ôn tập (Màu đỏ - logic SRS)
  Mastered = 3,   // Đã thuộc (Màu xanh)
}

// 2. Word Family (Mới - Cần cho mặt sau Flashcard)
export interface WordFamily {
  word: string;
  partOfSpeech: string; // n, v, adj...
  meaning?: string; // Optional
}

// 2.1 Collocation (Cụm từ hay đi với từ vựng)
export interface Collocation {
  phrase: string;
  meaning: string;
}

// 2.2 Synonym (Từ đồng nghĩa)
export interface Synonym {
  word: string;
  meaning: string;
}

// 2.3 Antonym (Từ trái nghĩa)
export interface Antonym {
  word: string;
  meaning: string;
}

// 3. Main Vocabulary Item (Cập nhật)
export interface VocabularyItem {
  id: number;
  word: string;
  meaning: string;
  pronunciation?: string;
  partOfSpeech?: string;
  type?: string; // Alias for partOfSpeech
  example?: string;
  exampleTranslation?: string;
  
  audioUrl?: string;
  imageUrl?: string;
  
  // Quan trọng cho bài học theo chủ đề
  topicId?: number; 
  
  // Quan trọng cho Flashcard mặt sau
  wordFamilies: WordFamily[]; 

  // Collocations, Synonyms, Antonyms
  collocations?: Collocation[];
  synonyms?: Synonym[];
  antonyms?: Antonym[];

  // User Progress
  status: VocabularyStatus;
  isBookmarked?: boolean; // Để user bookmark từ khó
  level?: number; // SRS Level (0-5)
  nextReviewAt?: string | Date; // SRS Next Review Date
}

// Alias for backward compatibility
export type VocabWord = VocabularyItem;

// 4. Topic (Mới - Dùng cho màn hình Home Vocabulary)
export interface Topic {
  id: number;
  title: string;
  level: 'Basic' | 'Intermediate' | 'Advanced';
  levelRange: string; // "0-450"
  imageUrl?: string;
  
  // SRS Fields - từ GetTopics() API
  currentLevel: number; // 0-5
  totalWords: number;
  learnedWords: number;
  nextReviewAt?: string; // ISO datetime
  canReviewNow: boolean;
  timeUntilReady: string; // "2d 3h", "4h 20m", etc
  wordCounts: Record<number, number>; // { 0: 5, 1: 3, 2: 2, ... }
  
  // Legacy fields (optional)
  slug?: string;
  description?: string;
  thumbnailUrl?: string;
  isCompleted?: boolean;
}

// 5. VocabStats (Giữ nguyên dùng cho Dashboard)
export interface VocabStats {
  totalVocabulary: number;
  learned: number;
  learning: number;
  mastered: number;
  dueForReview: number;
  progressPercent: number;
}

// Vocabulary Analysis by Level Types
export interface VocabTopicAnalysis {
  topicId: number;
  topicName: string;
  totalVocab: number;
  learnedVocab: number;
  currentLevel: number;
  maxLevel: number;
}

export interface VocabLevelAnalysis {
  level: 'Basic' | 'Intermediate' | 'Advanced';
  levelName: string;
  totalTopics: number;
  totalVocab: number;
  learnedVocab: number;
  progressPercent: number;
  topics: VocabTopicAnalysis[];
}

export interface Flashcard {
  id: number;
  word: string;
  meaning: string;
  pronunciation?: string;
  audioUrl?: string;
  imageUrl?: string;
}

export interface VocabularyTopic {
  id: number;
  topicGuid: string; // UUID for public URLs
  title: string;
  level: string;
  levelRange: string;
  description: string;
  totalWords: number;
  learnedWords: number;
  wordCount: number;
  isExplanationPremiumRequired?: boolean;
}



export interface QuestionVocab {
  id: number;
  questionNo: number;
  content: string;
  options: { label: string; content: string }[];
  correctOption: string; // Backend phải trả về cái này để chấm điểm
  shortExplanation?: string; // 1-sentence explanation from AI
  longExplanation?: string; // Detailed explanation with HTML formatting
  explanationLocked?: boolean;
}

// 2. Cấu trúc Response từ API
export interface QuestionVocabResponse {
  topicId: number;
  topicName: string;
  totalQuestions: number;
  questions: QuestionVocab[];
}

// 3. Cấu trúc lưu kết quả làm bài của User (FIX LỖI CHÍNH Ở ĐÂY)
export interface UserTestResult {
  questionId: number;
  userAnswer: string;
  correctOption: string;
  isCorrect: boolean;
}