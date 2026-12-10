import js from '@eslint/js';
import globals from 'globals';
import reactHooks from 'eslint-plugin-react-hooks';
import jsxA11y from 'eslint-plugin-jsx-a11y';
import tseslint from 'typescript-eslint';
import noFloatMoney from './eslint-rules/no-float-money.js';

const erpLocal = { rules: { 'no-float-money': noFloatMoney } };

export default tseslint.config(
  { ignores: ['**/dist/**', '**/node_modules/**', '**/generated/**', '**/*.tsbuildinfo'] },
  js.configs.recommended,
  ...tseslint.configs.recommended,
  {
    files: ['**/*.{ts,tsx}'],
    languageOptions: { globals: { ...globals.browser } },
    plugins: { 'react-hooks': reactHooks, 'jsx-a11y': jsxA11y, 'erp-local': erpLocal },
    rules: {
      ...reactHooks.configs.recommended.rules,
      ...jsxA11y.flatConfigs.recommended.rules,
      'erp-local/no-float-money': 'error',
      // Không lưu token/dữ liệu nhạy cảm vào storage trình duyệt (BLUEPRINT §5, EXPERIENCE §5).
      'no-restricted-globals': ['error',
        { name: 'localStorage', message: 'Không dùng localStorage (token/dữ liệu nhạy cảm). Dùng BFF cookie hoặc state server.' },
        { name: 'sessionStorage', message: 'Không dùng sessionStorage cho dữ liệu nhạy cảm.' },
      ],
    },
  },
  {
    files: ['**/*.{js,mjs}'],
    languageOptions: { globals: { ...globals.node } },
  },
);
