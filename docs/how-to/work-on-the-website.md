# Work on the website

The user manual at <https://holonterm.com> is built from `site/` with [Astro Starlight](https://starlight.astro.build). It requires Node.js 22.23 or later.

```sh
cd site
npm install
npm run dev      # preview at http://localhost:4321
npm run build    # check that it builds
```

## Pages

English pages are in `site/src/content/docs/`, Japanese pages in `site/src/content/docs/ja/` under the same names. Change both together. Link to other pages by their path, such as `/reference/keys/` or `/ja/reference/keys/`.

## Publishing

A push to `main` that changes the site publishes it with GitHub Actions (`.github/workflows/site.yml`).
