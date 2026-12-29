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

Publishing a GitHub release publishes the website as it is at the release's tag, with GitHub Actions (`.github/workflows/site.yml`). Merging into `main` publishes nothing, so update the manual on the same branch as the feature it describes.

To publish without a release, such as to correct a mistake, run the workflow by hand:

```sh
gh workflow run site.yml --ref main
```

This publishes everything on `main`, including pages about features that are not released yet.
