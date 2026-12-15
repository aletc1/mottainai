import { screen, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { saveStoredFocus } from '@/lib/stored-focus';
import { list } from '@/test/focus-fixtures';
import { renderAt } from '@/test/render';
import { OfflinePage } from './offline-page';

describe('the page that opens with no connection', () => {
  it('explains it and offers to try again, and shows nothing else when no list was stored', () => {
    renderAt(<OfflinePage />, '/');

    expect(screen.getByRole('heading', { name: 'You are offline' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /try again/i })).toBeInTheDocument();
    expect(screen.queryByTestId('focus-table')).not.toBeInTheDocument();
  });

  it('shows the last list of "En el foco" that was loaded, with its date, when the app is reopened offline', () => {
    saveStoredFocus('region:Europe', list({ scope: 'region:Europe' }), new Date('2026-12-14T09:00:00Z'));
    renderAt(<OfflinePage />, '/');

    expect(screen.getByRole('heading', { name: 'You are offline' })).toBeInTheDocument();
    expect(screen.getByText('You are offline. This is the last list you loaded, on 14/12/2026.')).toBeInTheDocument();
    expect(within(screen.getByTestId('focus-table')).getByText('Alfa Salud')).toBeInTheDocument();
  });
});
