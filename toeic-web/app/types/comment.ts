export interface Comment {
  id: number;
  testId: number;
  userId: number;
  userName: string;
  fullName: string;
  userAvatar?: string | null;
  parentCommentId?: number | null;
  content: string;
  createdAt: string;
  updatedAt?: string | null;
  likeCount: number;
  isLikedByCurrentUser: boolean;
  replies: Comment[];
}

export interface CommentListResponse {
  items: Comment[];
  total: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface GetCommentsParams {
  testId: string | number;
  page?: number;
  pageSize?: number;
  sortBy?: 'newest' | 'oldest' | 'mostLiked';
}

export interface CreateCommentPayload {
  content: string;
  parentCommentId?: number | null;
}

export interface UpdateCommentPayload {
  content: string;
}