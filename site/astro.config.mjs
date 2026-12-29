import { defineConfig } from 'astro/config';
import starlight from '@astrojs/starlight';

const section = (label, ja, directory) => ({ label, translations: { ja }, items: [{ autogenerate: { directory } }] });

export default defineConfig({
  site: 'https://holonterm.com',
  integrations: [
    starlight({
      title: 'HolonTerm',
      logo: { src: '../art/icon.svg' },
      favicon: '/favicon.svg',
      social: [{ icon: 'github', label: 'GitHub', href: 'https://github.com/nakaken0629/HolonTerm' }],
      defaultLocale: 'root',
      locales: { root: { label: 'English', lang: 'en' }, ja: { label: '日本語', lang: 'ja' } },
      customCss: ['./src/styles/theme.css'],
      sidebar: [
        { label: 'Install', translations: { ja: 'インストール' }, slug: 'install' },
        section('Tutorial', 'チュートリアル', 'tutorials'),
        section('How-to guides', '使い方', 'how-to'),
        section('Reference', 'リファレンス', 'reference'),
      ],
    }),
  ],
});
