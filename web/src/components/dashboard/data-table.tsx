import type { ReactNode } from 'react';
import { cn } from '@/lib/utils';

export interface DataColumn {
  key: string;
  header: string;
  /** Numbers read better flush right. */
  numeric?: boolean;
}

/** The plain table behind a chart: the same numbers, for a screen reader, a keyboard and anybody who wants to read rather than look. */
export function DataTable({
  caption,
  columns,
  rows
}: {
  caption: string;
  columns: DataColumn[];
  rows: Record<string, ReactNode>[];
}) {
  return (
    <div className="overflow-x-auto">
      <table className="w-full text-sm">
        <caption className="sr-only">{caption}</caption>
        <thead>
          <tr className="border-b text-muted-foreground">
            {columns.map((column) => (
              <th
                key={column.key}
                scope="col"
                className={cn('py-1.5 pr-3 font-medium whitespace-nowrap', column.numeric ? 'text-right' : 'text-left')}
              >
                {column.header}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.map((row, index) => (
            <tr key={index} className="border-b last:border-0">
              {columns.map((column, c) =>
                c === 0 ? (
                  <th key={column.key} scope="row" className="py-1.5 pr-3 text-left font-normal whitespace-nowrap">
                    {row[column.key]}
                  </th>
                ) : (
                  <td
                    key={column.key}
                    className={cn('py-1.5 pr-3 whitespace-nowrap', column.numeric && 'text-right tabular-nums')}
                  >
                    {row[column.key]}
                  </td>
                )
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
