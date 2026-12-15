import { Modal } from '@/components/modal';
import type { FunnelQuotedParameters } from '@/hooks/data/market-focus';
import { useT } from '@/lib/i18n/use-t';
import { quotedText } from '@/pages/market/focus/quoted-text';

/** "How it is calculated": the five steps of the screen in plain words, with the numbers of the run being looked at. */
export function HowDialog({ parameters, onClose }: { parameters: FunnelQuotedParameters; onClose: () => void }) {
  const h = useT().market.focus.how;
  const q = quotedText(parameters);
  return (
    <Modal title={h.title} onClose={onClose}>
      <p className="text-sm">{h.intro}</p>
      <ol className="list-decimal space-y-2 pl-5 text-sm">
        {h.stages(q).map((stage) => (
          <li key={stage.name}>
            <span className="font-medium">{stage.name}.</span> {stage.text}
          </li>
        ))}
      </ol>
      <p className="text-sm text-muted-foreground">{h.lists(q)}</p>
    </Modal>
  );
}
