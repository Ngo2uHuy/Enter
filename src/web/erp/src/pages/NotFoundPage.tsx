import { useTranslation } from 'react-i18next';
import { EmptyState } from '@erp/design-system';

export function NotFoundPage() {
  const { t } = useTranslation();
  return <EmptyState title={t('page.notFound')} description="" />;
}
