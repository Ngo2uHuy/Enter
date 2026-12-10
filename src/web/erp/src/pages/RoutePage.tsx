import { useTranslation } from 'react-i18next';
import { Notice, PermissionDeniedState } from '@erp/design-system';
import type { RouteDef } from '../routes/registry';
import { useCompanyScope } from '../session/CompanyScope';

/**
 * Cổng quyền + placeholder cho route đã đăng ký. Màn hình thật thay thế ở work package tương ứng.
 * Khi thiếu quyền không hiển thị tiêu đề/số liệu của tài liệu (UX-R05); route blocked không có UI luồng.
 */
export function RoutePage({ def }: { def: RouteDef }) {
  const { t } = useTranslation();
  const { can } = useCompanyScope();
  if (!can(def.permission)) return <PermissionDeniedState />;

  return (
    <section className="mt-3">
      <h1 className="text-xl font-semibold">{t(`routes.${def.capability}:${def.path}`)}</h1>
      <p className="mt-1 text-xs text-fg-muted">
        {t('page.capability')}: <span className="font-mono">{def.capability}</span>
      </p>
      <div className="mt-4 max-w-2xl">
        {def.blockedBy ? (
          <Notice tone="warning" title={t('page.blockedTitle')}>{t('page.blockedDetail')}</Notice>
        ) : (
          <Notice title={t('page.notImplemented')}>{t('page.notImplementedDetail')}</Notice>
        )}
      </div>
    </section>
  );
}
