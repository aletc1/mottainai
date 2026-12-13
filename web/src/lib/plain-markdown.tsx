import type { ReactNode } from 'react';

/**
 * Renders the text of a saved analysis: plain text with the minimum of markdown (bold, bullet and numbered lists, paragraphs). It builds React elements from text, so whatever
 * Claude wrote (HTML included) is shown as text and never as markup; there is no `dangerouslySetInnerHTML` and no link, image or code support on purpose.
 */
export function PlainMarkdown({ text }: { text: string }) {
  return (
    <div className="space-y-2 text-sm leading-relaxed">
      {parseBlocks(text).map((block, index) => renderBlock(block, index))}
    </div>
  );
}

type Block = { kind: 'p'; lines: string[] } | { kind: 'ul' | 'ol'; items: string[] };

const BULLET = /^\s*[-*]\s+(.*)$/;
const NUMBERED = /^\s*\d+[.)]\s+(.*)$/;

function parseBlocks(text: string): Block[] {
  const result: Block[] = [];
  for (const line of text.replace(/\r\n?/g, '\n').split('\n')) {
    if (line.trim() === '') {
      result.push({ kind: 'p', lines: [] });
      continue;
    }
    const bullet = BULLET.exec(line);
    const numbered = bullet ? null : NUMBERED.exec(line);
    const kind = bullet ? 'ul' : numbered ? 'ol' : 'p';
    const content = (bullet ?? numbered)?.[1] ?? line.trim();
    const last = result[result.length - 1];
    if (kind === 'p') {
      // A blank line leaves an empty paragraph behind, which the next text goes into.
      if (last?.kind === 'p') last.lines.push(content);
      else result.push({ kind: 'p', lines: [content] });
    } else if (last?.kind === kind) {
      last.items.push(content);
    } else {
      result.push({ kind, items: [content] });
    }
  }
  return result.filter((block) => (block.kind === 'p' ? block.lines.length > 0 : true));
}

function renderBlock(block: Block, index: number): ReactNode {
  if (block.kind === 'p') {
    return (
      <p key={index}>
        {block.lines.map((line, i) => (
          <span key={i}>
            {i > 0 && <br />}
            {inline(line)}
          </span>
        ))}
      </p>
    );
  }
  const items = block.items.map((item, i) => <li key={i}>{inline(item)}</li>);
  return block.kind === 'ul' ? (
    <ul key={index} className="list-disc space-y-1 pl-5">
      {items}
    </ul>
  ) : (
    <ol key={index} className="list-decimal space-y-1 pl-5">
      {items}
    </ol>
  );
}

function inline(line: string): ReactNode[] {
  return line
    .split(/(\*\*[^*]+\*\*)/g)
    .map((part, index) =>
      part.startsWith('**') && part.endsWith('**') && part.length > 4 ? (
        <strong key={index}>{part.slice(2, -2)}</strong>
      ) : (
        part
      )
    );
}
