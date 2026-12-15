"use client";

import { Users, CheckCircle, FileText, HelpCircle, Target, TrendingUp } from "lucide-react";
import type { DashboardStats } from "@/app/types";

interface DashboardTabProps {
  stats: DashboardStats | null;
}

export default function DashboardTab({ stats }: DashboardTabProps) {
  if (!stats) return null;

  return (
    <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4 sm:gap-6"> 
      

     

      <div className="bg-white dark:bg-gray-800 rounded-2xl shadow-sm p-4 sm:p-6 border border-gray-100 dark:border-gray-700">
        <div className="flex items-center justify-between">
          <div>
            <p className="text-gray-500 dark:text-gray-400 text-xs sm:text-sm">Tổng Đề thi</p>
            <p className="text-2xl sm:text-3xl font-bold text-gray-800 dark:text-gray-100">{stats.totalTests}</p>
          </div>
          <div className="w-12 h-12 sm:w-14 sm:h-14 bg-purple-100 dark:bg-purple-900/30 rounded-2xl flex items-center justify-center">
            <FileText className="w-6 h-6 sm:w-7 sm:h-7 text-purple-600" />
          </div>
        </div>
      </div>

      <div className="bg-white dark:bg-gray-800 rounded-2xl shadow-sm p-4 sm:p-6 border border-gray-100 dark:border-gray-700">
        <div className="flex items-center justify-between">
          <div>
            <p className="text-gray-500 dark:text-gray-400 text-xs sm:text-sm">Tổng Câu hỏi</p>
            <p className="text-2xl sm:text-3xl font-bold text-gray-800 dark:text-gray-100">{stats.totalQuestions}</p>
          </div>
          <div className="w-12 h-12 sm:w-14 sm:h-14 bg-orange-100 dark:bg-orange-900/30 rounded-2xl flex items-center justify-center">
            <HelpCircle className="w-6 h-6 sm:w-7 sm:h-7 text-orange-600" />
          </div>
        </div>
      </div>

      <div className="bg-white dark:bg-gray-800 rounded-2xl shadow-sm p-4 sm:p-6 border border-gray-100 dark:border-gray-700">
        <div className="flex items-center justify-between">
          <div>
            <p className="text-gray-500 dark:text-gray-400 text-xs sm:text-sm">Tổng lượt thi</p>
            <p className="text-2xl sm:text-3xl font-bold text-gray-800 dark:text-gray-100">{stats.totalAttempts}</p>
          </div>
          <div className="w-12 h-12 sm:w-14 sm:h-14 bg-indigo-100 dark:bg-indigo-900/30 rounded-2xl flex items-center justify-center">
            <Target className="w-6 h-6 sm:w-7 sm:h-7 text-indigo-600" />
          </div>
        </div>
      </div>

      
    </div>
  );
}
