import { Check, Languages } from 'lucide-react';
import { DropdownMenu } from 'radix-ui';
import { Button } from '@/components/ui/button';
import { LANGUAGES, setLanguage, type Language } from '@/lib/i18n/language';
import { useLanguage, useT } from '@/lib/i18n/use-t';

/**
 * The language menu: an icon next to the brand. Its name is bilingual on purpose, so someone who cannot read the current language can still find it.
 * Each option is written in its own language and tagged with `lang`, so screen readers pronounce it properly.
 */
export function LanguageSwitcher({ className }: { className?: string }) {
  const language = useLanguage();
  const t = useT();

  return (
    // Not modal: the modal menu locks scrolling by injecting a <style> element, which the page's CSP (no inline styles) refuses.
    <DropdownMenu.Root modal={false}>
      <DropdownMenu.Trigger asChild>
        <Button variant="ghost" size="icon" className={className} aria-label={t.common.language}>
          <Languages />
        </Button>
      </DropdownMenu.Trigger>
      <DropdownMenu.Portal>
        <DropdownMenu.Content
          align="start"
          sideOffset={6}
          className="z-50 min-w-36 rounded-lg border bg-popover p-1 text-popover-foreground shadow-md"
        >
          <DropdownMenu.RadioGroup value={language} onValueChange={(value) => setLanguage(value as Language)}>
            {LANGUAGES.map(({ code, label }) => (
              <DropdownMenu.RadioItem
                key={code}
                value={code}
                lang={code}
                className="flex cursor-default items-center justify-between gap-3 rounded-md px-2.5 py-1.5 text-sm outline-none select-none data-[highlighted]:bg-muted"
              >
                {label}
                <DropdownMenu.ItemIndicator>
                  <Check className="size-4" aria-hidden="true" />
                </DropdownMenu.ItemIndicator>
              </DropdownMenu.RadioItem>
            ))}
          </DropdownMenu.RadioGroup>
        </DropdownMenu.Content>
      </DropdownMenu.Portal>
    </DropdownMenu.Root>
  );
}
