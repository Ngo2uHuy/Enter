import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router-dom';
import { Select } from '@erp/design-system';
import { useSession } from '../session/SessionProvider';

/** Shared navigation guard quyết định discard; cache chỉ dọn sau khi đổi context thành công. */
export function CompanySelector({ tenantId, companyId }: { tenantId: string; companyId: string }) {
  const { t } = useTranslation();
  const session = useSession();
  const navigate = useNavigate();

  const tenant = session.memberships.find((m) => m.tenantId === tenantId);
  const options = (tenant?.companies ?? []).map((c) => ({ value: c.id, label: `${c.code} — ${c.name}` }));

  const switchTo = (next: string) => {
    void navigate(`/t/${encodeURIComponent(tenantId)}/c/${encodeURIComponent(next)}/workspace`);
  };

  return (
    <>
      <label className="flex min-w-0 flex-1 items-center gap-2 text-sm md:max-w-sm">
        <span className="hidden shrink-0 text-fg-muted lg:inline">{t('shell.company')}</span>
        <Select
          aria-label={t('shell.companySelectorLabel')}
          className="min-w-0 w-full"
          options={options}
          value={companyId}
          onChange={(e) => {
            const next = e.target.value;
            if (!next || next === companyId) return;
            switchTo(next);
          }}
        />
      </label>
    </>
  );
}
