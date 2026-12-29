# CLAUDE.md

## Concept

Simple inside. Stunning outside. See [CONTRIBUTING.md](CONTRIBUTING.md) for how to apply it to a change.

## Language

- Write all deliverables in English. This includes source code, comments, identifiers, UI text, test names, commit messages and documentation.
- Write all GitHub issues and pull requests (titles, descriptions and comments) in English.

The one exception is the Japanese version of the user manual, under `site/src/content/docs/ja/`.

This rule covers what goes into the repository and onto GitHub. It does not change the language used to talk with the user.

## Documentation

Write documentation according to [Diátaxis](https://diataxis.fr). Every document has exactly one of these four types:

| Type | Purpose | Reader is |
|---|---|---|
| Tutorial | Learning by doing: a guided lesson with a result that is sure to work | studying, and acting |
| How-to guide | Steps that solve a specific, real task | working, and acting |
| Reference | Accurate, neutral description of commands, keys, settings and behavior | working, and looking up |
| Explanation | Background, design decisions and trade-offs | studying, and reflecting |

- Do not mix types in one document. Link to the other document instead.
- Documents for users are the manual published at holonterm.com, under `site/src/content/docs/`. Documents for developers are under `docs/`.
- In either place, sort them into `tutorials/`, `how-to/`, `reference/` or `explanation/`. Create a directory when its first document is written.
- Every page of the manual exists in English and, under `ja/`, in Japanese. Change both together.
- `README.md` is the entry point: keep it to a short introduction and links into `docs/`.
- When behavior changes, update the affected documents in the same change.
