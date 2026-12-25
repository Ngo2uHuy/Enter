import { QueryClient, keepPreviousData } from '@tanstack/react-query';
import { isApiError } from './problem';

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 60_000,
      gcTime: 10 * 60_000,
      placeholderData: keepPreviousData,
      // Chỉ retry lỗi tạm thời; 4xx là kết quả nghiệp vụ/quyền, retry vô ích.
      retry: (count, error) => count < 2 && (!isApiError(error) || error.kind === 'network' || error.kind === 'server'),
      refetchOnWindowFocus: false,
      refetchOnReconnect: 'always',
    },
    // Mutation không tự retry: retry tài chính phải đi qua Idempotency-Key do người dùng chủ động.
    mutations: { retry: false },
  },
});
