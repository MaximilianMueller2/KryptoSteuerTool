// @ts-check
const eslint = require('@eslint/js');
const tseslint = require('typescript-eslint');
const angular = require('angular-eslint');

module.exports = tseslint.config(
  {
    files: ['**/*.ts'],
    extends: [
      eslint.configs.recommended,
      ...tseslint.configs.recommended,
      ...tseslint.configs.stylistic,
      ...angular.configs.tsRecommended,
    ],
    processor: angular.processInlineTemplates,
    rules: {
      '@angular-eslint/directive-selector': ['error', { type: 'attribute', prefix: 'ks', style: 'camelCase' }],
      '@angular-eslint/component-selector': ['error', { type: 'element', prefix: 'ks', style: 'kebab-case' }],
    },
  },
  {
    // Markt und eigene Daten bleiben getrennt (docs/32-konformitaet.md): Marktseiten zeigen allen dasselbe.
    files: ['market', 'coins', 'equities', 'outlook', 'indicators', 'risk', 'bitcoin', 'knowledge'].map((p) => `src/app/pages/${p}/**/*.ts`).concat('src/app/core/news/**/*.ts'),
    rules: {
      'no-restricted-imports': ['error', { patterns: [{ group: ['**/api/wealth-api', '**/api/finance-api', '**/api/money-ai-api', '**/core/stores/**', '**/core/freshness/**', '**/pages/wealth/**', '**/wealth/**', '**/finance/**', '**/filing/**'], message: 'Marktseiten kennen keine Daten des Nutzers (docs/32-konformitaet.md).' }, { group: ['**/api/ks-api'], importNames: ['KsApi'], message: 'Marktseiten kennen keine Daten des Nutzers (docs/32-konformitaet.md).' }] }],
    },
  },
  {
    files: ['**/*.html'],
    extends: [...angular.configs.templateRecommended, ...angular.configs.templateAccessibility],
    rules: {},
  },
);
