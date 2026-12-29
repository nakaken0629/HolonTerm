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

1. [Build the app](docs/how-to/build.md) and [run the tests](docs/how-to/run-the-tests.md).
2. Keep logic that does not need Unity in `Assets/HolonTerm/Core`, and cover it with tests in `tests/CoreTests.cs`.
3. If behavior changes, update the affected documents in the same pull request: developer documents in `docs/`, and both languages of the manual in `site/`.
4. Say in the pull request what you verified by hand and on which OS.

## Conventions

- Write code, comments, documentation, commit messages, issues and pull requests in English. The manual on the website is also published in Japanese.
- Documentation follows [Diátaxis](https://diataxis.fr): tutorials, how-to guides, reference and explanation are kept in separate documents.
- Commit the `.meta` file that Unity creates for every new file under `Assets/`.

By contributing you agree that your work is released under the [MIT License](LICENSE).
