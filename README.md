# HolonTerm

A cyberpunk terminal for macOS, Windows and Linux in which terminal windows float in cyberspace. Built with Unity.

[![Watch the demo on YouTube](docs/images/demo.jpg)](https://youtu.be/7QnveVEo-k8)

![Two connections, each inside its own sphere and joined by cables carrying data](docs/images/connections.jpg)

Running `ssh` in a HolonTerm shell opens the connection in a new window, farther into the distance, inside its own sphere and joined to the previous one by a data cable.

![A terminal window floating in cyberspace, with two connections behind it](docs/images/terminal.jpg)

## Using HolonTerm

The manual is at **[holonterm.com](https://holonterm.com)** (English and [Japanese](https://holonterm.com/ja/)): installation, a tutorial, how-to guides and reference.

## Status

HolonTerm is in early development. On macOS, install it with `brew install --cask nakaken0629/tap/holonterm`. On Windows, download it from [GitHub Releases](https://github.com/nakaken0629/HolonTerm/releases/latest). Linux packages (`.deb` and `.rpm`) come with releases from 0.2.0. You can also [build it yourself](docs/how-to/build.md).

Known limits:

- Only ssh connections open new windows. telnet is out of scope.
- On Windows, typing, mouse operation, input methods and password prompts have had little testing.
- On Linux, the app has been tried only in virtual machines: Ubuntu 22.04 with GNOME, and Debian 13 and Fedora 45 with Xfce. Japanese input [does not work](https://github.com/nakaken0629/HolonTerm/issues/25). Sound has not been verified.
- To open windows for further connections, HolonTerm loads shell functions on the servers you connect to. See [how it works](docs/explanation/how-new-windows-open.md).

## Developer documentation

**How-to guides**
- [Build HolonTerm](docs/how-to/build.md)
- [Run the tests](docs/how-to/run-the-tests.md)
- [Use the ssh test servers](docs/how-to/use-the-ssh-test-servers.md)
- [Publish a release](docs/how-to/release.md)
- [Work on the website](docs/how-to/work-on-the-website.md)

**Explanation**
- [Architecture](docs/explanation/architecture.md)
- [How new windows are opened](docs/explanation/how-new-windows-open.md)

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Report security problems as described in [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE)
