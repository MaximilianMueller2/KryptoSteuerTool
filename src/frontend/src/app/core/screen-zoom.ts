/**
 * Auf sehr großen Bildschirmen wächst die ganze Oberfläche mit (`--ks-zoom` in styles.scss). Der Browser meldet Zeiger und `getBoundingClientRect` dann in Fensterpixeln, Breiten aus
 * `offsetWidth` und `ResizeObserver` und alles in CSS aber in Pixeln vor der Vergrößerung. Wer beides mischt, teilt Fensterpixel durch diesen Wert.
 */
export const zoomOf = (e: Element | null | undefined): number => (e as { currentCSSZoom?: number } | null | undefined)?.currentCSSZoom || 1;
