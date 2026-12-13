import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { ChartFigure, LegendItem } from './chart-figure';
import { DataTable } from './data-table';

function renderFigure() {
  return render(
    <ChartFigure
      title="Last 12 months"
      summary="Income exceeded spending in 9 of 12 months."
      legend={<LegendItem color="var(--series-1)" label="Income" />}
      table={
        <DataTable
          caption="Income and spending by month"
          columns={[
            { key: 'month', header: 'Month' },
            { key: 'income', header: 'Income', numeric: true }
          ]}
          rows={[{ month: 'enero', income: '1.000,00 €' }]}
        />
      }
    >
      <div data-testid="chart">chart</div>
    </ChartFigure>
  );
}

describe('ChartFigure', () => {
  it('is a figure named by its title and described by its summary', () => {
    renderFigure();
    const figure = screen.getByRole('figure', { name: 'Last 12 months' });
    expect(figure).toHaveAccessibleDescription('Income exceeded spending in 9 of 12 months.');
  });

  it('swaps the chart for the table of the same numbers, and back', () => {
    renderFigure();
    const toggle = screen.getByRole('button', { name: 'Show table' });
    expect(toggle).toHaveAttribute('aria-expanded', 'false');
    expect(screen.getByTestId('chart')).toBeInTheDocument();

    fireEvent.click(toggle);
    expect(screen.queryByTestId('chart')).not.toBeInTheDocument();
    expect(screen.getByRole('table', { name: 'Income and spending by month' })).toBeInTheDocument();
    expect(screen.getByRole('rowheader', { name: 'enero' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Show chart' })).toHaveAttribute('aria-expanded', 'true');

    fireEvent.click(screen.getByRole('button', { name: 'Show chart' }));
    expect(screen.getByTestId('chart')).toBeInTheDocument();
  });

  it('names every series in the legend with text', () => {
    renderFigure();
    expect(screen.getByText('Income')).toBeInTheDocument();
  });
});
