import { useLanguage } from '@/lib/i18n/use-t';
import type { LegalDocumentContent } from './legal-types';

/** A legal text in the language of the screen (the language menu in the header changes it). */
export function LegalDocument({ content }: { content: LegalDocumentContent }) {
  const language = useLanguage();
  const text = content[language];

  return (
    <article lang={language} className="space-y-6">
      <div className="space-y-1">
        <h1 className="text-2xl font-semibold tracking-tight">{text.title}</h1>
        <p className="text-sm text-muted-foreground">{text.updated}</p>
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
