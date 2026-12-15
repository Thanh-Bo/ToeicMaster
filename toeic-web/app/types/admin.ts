

export interface AdminUser {
  id: number;
  email: string;
  fullName: string;
  role: string;
  isActive: boolean;
  isPremium?: boolean;
  premiumExpiredAt?: string | null;
  createdAt: string;
  totalTests: number;
}

export interface AdminTest {
  id: number;
  title: string;
  type: string;
  duration: number;
  totalQuestions: number;
  isActive: boolean;
  isExplanationPremiumRequired: boolean;
  createdAt: string;
}

export interface AdminQuestion {
  id: number;
  testId: number;
  partNumber: number;
  questionNo: number;
  content: string;
  correctOption: string;
}

// Dashboard Admin
export interface DashboardAdminStats {
  totalUsers: number;
  totalTests: number;
  totalQuestions: number;
  totalAttempts: number;
  activeUsers: number;
  newUsersToday: number;
  totalLearningTimeMinutes : number ;
}

export interface TestHistoryItem {
  attemptId: number;  // Internal ID (not exposed in URLs)
  attemptGuid: string; // UUID for public URLs
  testId: number;
  testTitle: string;
  totalScore: number;
  totalQuestions: number;
  correctAnswers: number;
  listeningScore: number | null;
  readingScore: number | null;
  startedAt: string;
  completedAt: string;
  status: string;
}
