import { useQuery } from '@tanstack/react-query';
import { createContext, useContext, type ReactNode } from 'react';
import { ErrorState, LoadingState } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { isApiError } from '../api/problem';
import { config } from '../config';
import { sessionSchema, type Session } from './types';

const SessionContext = createContext<Session | null>(null);

export function SessionProvider({ children }: { children: ReactNode }) {
  const q = useQuery({
    queryKey: ['session'],
    queryFn: async ({ signal }) => sessionSchema.parse((await apiFetch<unknown>(config.sessionUrl, { signal })).data),
  });
  if (q.isPending) return <LoadingState className="min-h-screen" />;
  if (q.isError) {
    return (
      <div className="mx-auto max-w-lg p-6">
        <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      </div>
    );
  }
  return <SessionContext.Provider value={q.data}>{children}</SessionContext.Provider>;
}

export function useSession(): Session {
  const s = useContext(SessionContext);
  if (!s) throw new Error('useSession cần SessionProvider');
  return s;
}
