/** Der Dienst für Schlagzeilen trennt Satzzeichen mit Leerzeichen ab („$7 . 3B“, „S & P“); hier stehen sie wieder wie im Original. */
export const tidyTitle = (title: string): string =>
  title
    .replace(/(\d) ([.,]) (?=\d)/g, '$1$2')
    .replace(/\b([A-Z]) \. ([A-Z]) \./g, '$1.$2.')
    .replace(/\b([A-Z]) & ([A-Z])\b/g, '$1&$2')
    .replace(/([$€£]) (?=\d)/g, '$1')
    .replace(/(\d) %/g, '$1%')
    .replace(/ ([.,:;!?)\]])/g, '$1')
    .replace(/([([]) /g, '$1')
    .replace(/ (['’]) ?(s|t|re|ve|ll|d|m)\b/gi, '$1$2')
    .replace(/\s{2,}/g, ' ')
    .trim();
