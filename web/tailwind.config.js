/** @type {import('tailwindcss').Config} */
export default {
  darkMode: 'class',
  content: ['./index.html', './src/**/*.{js,ts,jsx,tsx}'],
  theme: {
    extend: {
      fontFamily: {
        display: ['Fredoka', 'Nunito', 'system-ui', 'sans-serif'],
        body: ['Nunito', 'system-ui', 'sans-serif'],
      },
      colors: {
        cream: '#FFFBF5',
        oat: '#F6EFE4',
        sage: {
          50: '#F1F7F4',
          100: '#DCECE3',
          200: '#BDDAC9',
          400: '#84B79C',
          500: '#5D9B7C',
          600: '#477D62',
          700: '#35604B',
        },
        terracotta: {
          50: '#FDF3F0',
          100: '#F9E1D9',
          400: '#EB957E',
          500: '#DF755A',
          600: '#BA543C',
        },
        blush: {
          50: '#FFF4F5',
          100: '#FFE4E7',
          400: '#F29DAA',
          500: '#E57A8C',
          600: '#C45A6D',
        },
        amberwarm: {
          50: '#FFF8E8',
          100: '#FFECC2',
          400: '#F9C45E',
          500: '#F0A435',
          600: '#C97D19',
        },
        ink: '#2F3A34',
        muted: '#6E7C74',
      },
      boxShadow: {
        duo: '0 4px 0 0 rgba(47, 58, 52, 0.08)',
        'duo-sage': '0 4px 0 0 #477D62',
        'duo-terra': '0 4px 0 0 #BA543C',
        'duo-blush': '0 4px 0 0 #C45A6D',
        'duo-amber': '0 4px 0 0 #C97D19',
        card: '0 3px 0 0 #E8DFD1',
      },
    },
  },
  plugins: [],
};
