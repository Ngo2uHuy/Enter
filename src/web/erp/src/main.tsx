import { QueryClientProvider } from '@tanstack/react-query';
import { StrictMode, useEffect } from 'react';
import { createRoot } from 'react-dom/client';
import { I18nextProvider, useTranslation } from 'react-i18next';
import { RouterProvider } from 'react-router-dom';
import { DsMessagesProvider, ThemeProvider, dsMessagesEn, dsMessagesVi } from '@erp/design-system';
import { setUnauthenticatedHandler } from './api/http';
import { queryClient } from './api/queryClient';
import { config } from './config';
import i18n from './i18n';
import { router } from './routes/router';
import { SessionProvider } from './session/SessionProvider';
import './index.css';

// 401: về BFF đăng nhập; chỉ gửi path nội bộ làm returnUrl, không token/PII.
setUnauthenticatedHandler(() => {
  const returnUrl = encodeURIComponent(window.location.pathname + window.location.search);
  window.location.assign(`${config.loginUrl}?returnUrl=${returnUrl}`);
});

function Providers() {
  const { i18n: inst } = useTranslation();
  useEffect(() => { document.documentElement.lang = inst.language; }, [inst.language]);
  return (
    <DsMessagesProvider messages={inst.language === 'en' ? dsMessagesEn : dsMessagesVi}>
      <SessionProvider>
        <RouterProvider router={router} />
      </SessionProvider>
    </DsMessagesProvider>
  );
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <I18nextProvider i18n={i18n}>
      <QueryClientProvider client={queryClient}>
        <ThemeProvider>
          <Providers />
        </ThemeProvider>
      </QueryClientProvider>
    </I18nextProvider>
  </StrictMode>,
);
