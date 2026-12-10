import { useTranslation } from 'react-i18next';
import { ErrorState, Notice } from '@erp/design-system';
import { isApiError, isConflictError, isUncertainMutationOutcome } from '../api/problem';
import { useCompanyScope } from '../session/CompanyScope';
import { useSession } from '../session/SessionProvider';

export function TenantScopeLabel() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const session = useSession();
  const tenant = session.memberships.find((item) => item.tenantId === scope.tenantId);
  return <p className="text-sm text-fg-muted">{t('iam.tenantScope', { name: tenant?.tenantName ?? scope.tenantId })}</p>;
}
export function IamMutationError({ error }: { error: unknown }) {
  const { t } = useTranslation();
  return isUncertainMutationOutcome(error) ? <Notice tone="warning" title={t('iam.unknown')}>{t('iam.unknownHint')}</Notice>
    : isConflictError(error) ? <Notice tone="warning" title={t('iam.conflict')}>{t('iam.conflictHint')}</Notice>
    : <ErrorState problem={isApiError(error) ? error.toProblem() : null} />;
}
