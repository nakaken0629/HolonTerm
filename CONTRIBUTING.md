# Contributing to HolonTerm

> **Simple inside. Stunning outside.**

Use this to judge a change:

- **Simple inside:** keep features few and the code plain. A new feature needs a strong reason.
- **Stunning outside:** visual effects are part of the product, not decoration. Make them look good, but never at the cost of readable text.

Bug reports, ideas and pull requests are welcome.

## Reporting a bug

Open an issue with your OS and its version, what you did, what you expected and what happened. Remove host names, user names and other private details from terminal output and screenshots.

Report security problems privately, as described in [SECURITY.md](SECURITY.md).

## Making a change

HolonTerm uses a simplified [GitHub flow](https://docs.github.com/en/get-started/using-github/github-flow): `main` is the only long-lived branch, and merging does not wait for automated test checks.

1. Before implementing a feature or fixing a bug, open an issue for it.
2. Create a branch from `main`, named after the issue, such as `12-tab-completion`.
3. [Build the app](docs/how-to/build.md) and make the change. Keep logic that does not need Unity in `Assets/HolonTerm/Core`, and cover it with tests in `tests/CoreTests.cs`.
4. [Run the tests](docs/how-to/run-the-tests.md) on your machine.
5. If behavior changes, update the affected documents on the same branch: developer documents in `docs/`, and both languages of the manual in `site/`.
6. Open a pull request into `main`:
   - Write the title as the line that should appear in the release notes.
   - Link the issue with `Closes #12`.
   - Label it `enhancement`, `bug` or `documentation`.
   - Say what you verified by hand and on which OS.
7. Merge it and delete the branch.

## Conventions

- Write code, comments, documentation, commit messages, issues and pull requests in English. The manual on the website is also published in Japanese.
- Documentation follows [Diátaxis](https://diataxis.fr): tutorials, how-to guides, reference and explanation are kept in separate documents.
- Commit the `.meta` file that Unity creates for every new file under `Assets/`.

By contributing you agree that your work is released under the [MIT License](LICENSE).
