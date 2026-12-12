import { LegalDocument } from './legal-document';
import { termsContent } from './terms-content';

export function TermsPage() {
  return <LegalDocument content={termsContent} />;
}
