import { Check, Copy } from 'lucide-react';
import { useState } from 'react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { formatDateTime } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

/** An invitation link, shown once. The secret is in its fragment; this page is the only place it exists in clear after creation. */
export function CopyLink({ link, expiresAt }: { link: string; expiresAt: string }) {
  const [copied, setCopied] = useState(false);
  const t = useT();

  return (
    <div className="space-y-2 rounded-lg border bg-muted/40 p-3">
      <p className="text-sm font-medium">{t.common.invitationLinkNotice}</p>
      <div className="flex gap-2">
        <Input
          readOnly
          value={link}
          onFocus={(event) => event.currentTarget.select()}
          aria-label={t.common.invitationLink}
        />
        <Button
          variant="outline"
          onClick={() => {
            void navigator.clipboard.writeText(link).then(() => setCopied(true));
          }}
        >
          {copied ? <Check /> : <Copy />}
          {copied ? t.common.copied : t.common.copy}
        </Button>
      </div>
      <p className="text-xs text-muted-foreground">{t.common.singleUseUntil(formatDateTime(expiresAt))}</p>
    </div>
  );
}
