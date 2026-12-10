import { createContext, useCallback, useContext, useEffect, useId, useMemo, useRef, useState, type ReactNode } from 'react';
import { useBlocker } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Button, Dialog } from '@erp/design-system';

interface DirtyRegistry {
  setDirty: (id: string, dirty: boolean, locked: boolean) => void;
  isAnyDirty: () => boolean;
  isAnyLocked: () => boolean;
}
const Ctx = createContext<DirtyRegistry | null>(null);

export function DirtyGuardProvider({ children }: { children: ReactNode }) {
  const { t } = useTranslation();
  const ids = useRef(new Set<string>());
  const lockedIds = useRef(new Set<string>());
  const [locked, setLocked] = useState(false);
  const setDirty = useCallback((id: string, dirty: boolean, hardLocked: boolean) => {
    if (dirty) ids.current.add(id); else ids.current.delete(id);
    if (hardLocked) lockedIds.current.add(id); else lockedIds.current.delete(id);
    setLocked(lockedIds.current.size > 0);
  }, []);
  const isAnyDirty = useCallback(() => ids.current.size > 0 || lockedIds.current.size > 0, []);
  const isAnyLocked = useCallback(() => lockedIds.current.size > 0, []);
  const blocker = useBlocker(isAnyDirty);

  // Đóng/reload tab khi còn ô chưa lưu.
  useEffect(() => {
    const h = (e: BeforeUnloadEvent) => { if (isAnyDirty()) e.preventDefault(); };
    window.addEventListener('beforeunload', h);
    return () => window.removeEventListener('beforeunload', h);
  }, [isAnyDirty]);

  const value = useMemo(() => ({ setDirty, isAnyDirty, isAnyLocked }), [setDirty, isAnyDirty, isAnyLocked]);
  const stay = () => { if (blocker.state === 'blocked') blocker.reset(); };
  return <Ctx.Provider value={value}>{children}
    <Dialog open={blocker.state === 'blocked'} onOpenChange={(open) => { if (!open) stay(); }}
      title={t(locked ? 'navigation.lockedTitle' : 'navigation.dirtyTitle')}
      description={t(locked ? 'navigation.lockedDescription' : 'navigation.dirtyDescription')}
      footer={<><Button onClick={stay}>{t('navigation.stay')}</Button>
        {!locked ? <Button variant="danger" onClick={() => { if (blocker.state === 'blocked' && !isAnyLocked()) blocker.proceed(); }}>{t('navigation.discard')}</Button> : null}</>} />
  </Ctx.Provider>;
}

/** Pending/unknown không được discard khi điều hướng SPA; retry giữ nguyên payload/key. */
export function useDirtyGuard(isDirty: boolean, locked = false) {
  const reg = useContext(Ctx);
  const id = useId();
  useEffect(() => {
    reg?.setDirty(id, isDirty, locked);
    return () => reg?.setDirty(id, false, false);
  }, [reg, id, isDirty, locked]);
}

export function useIsAnyDirty(): () => boolean {
  const reg = useContext(Ctx);
  if (!reg) throw new Error('useIsAnyDirty cần DirtyGuardProvider');
  return reg.isAnyDirty;
}

export function useIsAnyLocked(): () => boolean {
  const reg = useContext(Ctx);
  if (!reg) throw new Error('useIsAnyLocked cần DirtyGuardProvider');
  return reg.isAnyLocked;
}
