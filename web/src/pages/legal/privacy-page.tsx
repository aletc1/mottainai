import { LegalDocument } from './legal-document';
import { privacyContent } from './privacy-content';

export function PrivacyPage() {
  return <LegalDocument content={privacyContent} />;
}
