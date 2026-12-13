import { Check, Copy } from 'lucide-react';
import { useState } from 'react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { useT } from '@/lib/i18n/use-t';

/** A read-only value with a copy button, for what the person has to paste somewhere else. */
export function CopyField({
  label,
  value,
  copyLabel,
  copiedLabel
}: {
  label: string;
  value: string;
  /** Instead of the generic "Copy" (for example "Copy instruction"). */
  copyLabel?: string;
  copiedLabel?: string;
}) {
  const [copied, setCopied] = useState(false);
  const t = useT();

  return (
    <div className="flex gap-2">
      <Input readOnly value={value} aria-label={label} onFocus={(event) => event.currentTarget.select()} />
      <Button
        variant="outline"
        onClick={() => {
          void navigator.clipboard.writeText(value).then(() => {
            setCopied(true);
            setTimeout(() => setCopied(false), 2000);
          });
        }}
      >
        {copied ? <Check /> : <Copy />}
        {copied ? (copiedLabel ?? t.common.copied) : (copyLabel ?? t.common.copy)}
      </Button>
    </div>
  );
}
