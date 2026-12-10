import { createContext, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import type { Density, ThemeMode } from '@erp/configuration-contracts';

interface ThemeState {
  mode: ThemeMode;
  density: Density;
  setMode: (m: ThemeMode) => void;
  setDensity: (d: Density) => void;
}

const ThemeContext = createContext<ThemeState | null>(null);

// Chỉ giữ trong bộ nhớ; lưu preference theo user phía server (UXD-07) thay vì storage trình duyệt.
export function ThemeProvider({
  children, initialMode = 'light', initialDensity = 'comfortable',
}: { children: ReactNode; initialMode?: ThemeMode; initialDensity?: Density }) {
  const [mode, setMode] = useState<ThemeMode>(initialMode);
  const [density, setDensity] = useState<Density>(initialDensity);
  useEffect(() => {
    document.documentElement.dataset.theme = mode;
    document.documentElement.dataset.density = density;
  }, [mode, density]);
  const value = useMemo(() => ({ mode, density, setMode, setDensity }), [mode, density]);
  return <ThemeContext.Provider value={value}>{children}</ThemeContext.Provider>;
}

export function useTheme(): ThemeState {
  const ctx = useContext(ThemeContext);
  if (!ctx) throw new Error('useTheme cần ThemeProvider');
  return ctx;
}
