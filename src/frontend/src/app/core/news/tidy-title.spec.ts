import { tidyTitle } from './tidy-title';

describe('tidyTitle', () => {
  it.each([
    ['Bank buys $7 . 3B in bonds', 'Bank buys $7.3B in bonds'],
    ['Is the rally over ?', 'Is the rally over?'],
    ['S & P 500 falls 1 , 5 %', 'S&P 500 falls 1,5%'],
    ['U . S . jobs report : What to know', 'U.S. jobs report: What to know'],
    ['Fed \' s next move ( and why )', 'Fed\'s next move (and why)'],
    ['Stocks - live updates', 'Stocks - live updates'],
    ['Gold steady, oil up', 'Gold steady, oil up'],
  ])('%s', (raw, clean) => expect(tidyTitle(raw)).toBe(clean));
});
