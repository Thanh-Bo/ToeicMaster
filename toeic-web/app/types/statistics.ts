export interface DashboardStats {
  tests: {
    total: number;
    averageScore: number;
    bestScore: number;
    avgListening: number;
    avgReading: number;
  };
  practice: {
    totalSessions: number;
    totalQuestions: number;
    totalCorrect: number;
    accuracy: number;
    totalTimeMinutes: number;
  };
  bookmarks: number;
  vocabulary: {
    learned: number;
    mastered: number;
  };
  recentActivity: {
    testsLast7Days: number;
    practiceLast7Days: number;
  };
  totalAttempts  : number ; 
  totalQuestions : number ; 
  totalTests : number ; 

}
export interface PartAnalysisItem {
    partNumber : number ;
    name: string;
    type: string;
    totalQuestions: number;
    correctAnswers: number;
    accuracy: number;
    level: string;
    testQuestions: number;
    practiceQuestions: number;
}
export interface PartAnalysis {
 period : string ; 
  parts : PartAnalysisItem[];
  strengths : string []; 
  weaknesses : string []; 

  
}


export interface ProgressData {
  date: string;
  testScore: number | null;
  listeningScore: number | null;
  readingScore: number | null;
  practiceAccuracy: number | null;
  practiceQuestions: number;
}

export interface StreakData {
  currentStreak: number;
  longestStreak: number;
  totalActiveDays: number;
  last7Days: { date: string; dayName: string; hasActivity: boolean }[];
  todayActive: boolean;
}