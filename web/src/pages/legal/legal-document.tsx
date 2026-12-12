import { useState } from 'react';
import { Button } from '@/components/ui/button';
import type { LegalDocumentContent, LegalLanguage } from './legal-types';

const LANGUAGES: { code: LegalLanguage; label: string }[] = [
  { code: 'en', label: 'English' },
  { code: 'es', label: 'Español' }
];

function initialLanguage(): LegalLanguage {
  return typeof navigator !== 'undefined' && navigator.language.toLowerCase().startsWith('es') ? 'es' : 'en';
}

/** A legal text in English and Spanish, in the language of the browser to begin with. */
export function LegalDocument({ content }: { content: LegalDocumentContent }) {
  const [language, setLanguage] = useState<LegalLanguage>(initialLanguage);
  const text = content[language];

  return (
    <article lang={language} className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="space-y-1">
          <h1 className="text-2xl font-semibold tracking-tight">{text.title}</h1>
          <p className="text-sm text-muted-foreground">{text.updated}</p>
        </div>
        <div className="flex gap-1" role="group" aria-label="Language / Idioma">
          {LANGUAGES.map(({ code, label }) => (
            <Button
              key={code}
              type="button"
              size="sm"
              variant={code === language ? 'default' : 'outline'}
              aria-pressed={code === language}
              lang={code}
              onClick={() => setLanguage(code)}
            >
              {label}
            </Button>
          ))}
        </div>
      </div>

      <p className="leading-relaxed">{text.intro}</p>

      {text.sections.map((section) => (
        <section key={section.heading} className="space-y-2">
          <h2 className="text-lg font-semibold">{section.heading}</h2>
          {section.paragraphs?.map((paragraph) => (
            <p key={paragraph} className="leading-relaxed text-muted-foreground">
              {paragraph}
            </p>
          ))}
          {section.items && (
            <ul className="list-disc space-y-1.5 pl-5 text-muted-foreground">
              {section.items.map((item) => (
                <li key={item} className="leading-relaxed">
                  {item}
                </li>
              ))}
            </ul>
          )}
        </section>
      ))}
    </article>
  );
}
