import { AgoPipe, CompactPipe, WordsPipe } from './pipes';

describe('shared pipes', () => {
  it('formats relative times', () => {
    const ago = new AgoPipe();
    expect(ago.transform(new Date(Date.now() - 10_000))).toBe('just now');
    expect(ago.transform(new Date(Date.now() - 5 * 60_000))).toBe('5 min ago');
    expect(ago.transform(new Date(Date.now() + 2 * 3600_000))).toBe('in 2 h');
    expect(ago.transform(null)).toBe('—');
  });

  it('compacts large numbers', () => {
    expect(new CompactPipe().transform(12500)).toBe('12.5K');
    expect(new CompactPipe().transform(null)).toBe('—');
  });

  it('splits enum names into words', () => {
    expect(new WordsPipe().transform('CallBackLater')).toBe('Call back later');
  });
});
