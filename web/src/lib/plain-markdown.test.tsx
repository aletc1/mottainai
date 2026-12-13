import { render } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { PlainMarkdown } from './plain-markdown';

describe('PlainMarkdown', () => {
  it('renders paragraphs, bold, bullet lists and numbered lists', () => {
    const { container } = render(
      <PlainMarkdown text={'First **line**\nsecond line\n\n- one\n- two\n\n1. a\n2. b\n\nLast'} />
    );

    expect(container.querySelectorAll('p')).toHaveLength(2);
    expect(container.querySelector('strong')).toHaveTextContent('line');
    expect(container.querySelectorAll('ul li')).toHaveLength(2);
    expect(container.querySelectorAll('ol li')).toHaveLength(2);
    expect(container.querySelector('br')).not.toBeNull();
  });

  it('shows HTML as text: nothing Claude writes becomes markup', () => {
    const { container } = render(
      <PlainMarkdown
        text={'<script>window.hacked = 1</script> <img src=x onerror="window.hacked = 2"> [link](javascript:alert(1))'}
      />
    );

    expect(container.querySelector('script')).toBeNull();
    expect(container.querySelector('img')).toBeNull();
    expect(container.querySelector('a')).toBeNull();
    expect(container).toHaveTextContent('<script>window.hacked = 1</script>');
    expect((window as unknown as { hacked?: number }).hacked).toBeUndefined();
  });

  it('keeps a numbered list together when the items are separated by blank lines', () => {
    const { container } = render(
      <PlainMarkdown text={'1. Rates\n\n2. Currency\n\n3. Fees\n\nThen a paragraph.\n\n- a\n\n- b'} />
    );

    expect(container.querySelectorAll('ol')).toHaveLength(1);
    expect(container.querySelectorAll('ol li')).toHaveLength(3);
    expect(container.querySelectorAll('ul li')).toHaveLength(2);
    expect(container.querySelectorAll('p')).toHaveLength(1);
  });

  it('ignores empty input', () => {
    const { container } = render(<PlainMarkdown text={'\n\n  \n'} />);

    expect(container.querySelectorAll('p, ul, ol')).toHaveLength(0);
  });
});
