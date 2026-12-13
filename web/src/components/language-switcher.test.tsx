import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { getLanguage } from '@/lib/i18n/language';
import { useT } from '@/lib/i18n/use-t';
import { LanguageSwitcher } from './language-switcher';

function Probe() {
  const t = useT();
  return <p>{t.nav.items.home}</p>;
}

describe('LanguageSwitcher', () => {
  it('has a bilingual name, and switching changes the text, the document language and the stored choice', async () => {
    render(
      <>
        <LanguageSwitcher />
        <Probe />
      </>
    );
    expect(screen.getByText('Home')).toBeInTheDocument();

    const trigger = screen.getByRole('button', { name: 'Language / Idioma' });
    fireEvent.keyDown(trigger, { key: 'Enter' });
    expect(await screen.findByRole('menuitemradio', { name: 'English' })).toHaveAttribute('aria-checked', 'true');
    fireEvent.click(screen.getByRole('menuitemradio', { name: 'Español' }));

    expect(await screen.findByText('Inicio')).toBeInTheDocument();
    expect(getLanguage()).toBe('es');
    expect(document.documentElement.lang).toBe('es');
    expect(localStorage.getItem('mottainai.lang')).toBe('es');
  });
});
