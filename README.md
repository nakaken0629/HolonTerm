# HolonTerm

A cyberpunk terminal for macOS and Windows in which terminal windows float in cyberspace. Built with Unity.

![Two connections, each inside its own sphere and joined by cables carrying data](docs/images/connections.jpg)

Running `ssh` in a HolonTerm shell opens the connection in a new window, farther into the distance, inside its own sphere and joined to the previous one by a data cable.

![A terminal window floating in cyberspace, with two connections behind it](docs/images/terminal.jpg)

## Status

HolonTerm is in early development. There are no prebuilt downloads yet, so you [build it yourself](docs/how-to/build.md).

| | macOS | Windows 10 (1809) or later |
|---|---|---|
| First window | Your local shell (zsh or bash) | A menu of servers |
| ssh | System `ssh` | The OpenSSH client included in Windows |

Known limits:

- Only ssh connections open new windows. telnet is out of scope.
- On Windows, typing, mouse operation, input methods and password prompts have had little testing.
- To open windows for further connections, HolonTerm loads shell functions on the servers you connect to. See [how it works](docs/explanation/how-new-windows-open.md) and [how to connect without it](docs/how-to/connect-without-a-new-window.md).

## Documentation

**Tutorial** (learn by doing)
- [Your first connections with HolonTerm](docs/tutorials/first-connections.md)

**How-to guides** (get a task done)
- [Build HolonTerm](docs/how-to/build.md)
- [Use HolonTerm on Windows](docs/how-to/use-holonterm-on-windows.md)
- [Run the tests](docs/how-to/run-the-tests.md)
- [Publish a release](docs/how-to/release.md)
- [Keep several connections open](docs/how-to/keep-several-connections-open.md)
- [Connect without opening a new window](docs/how-to/connect-without-a-new-window.md)
- [Use the ssh test servers](docs/how-to/use-the-ssh-test-servers.md)

**Reference** (look things up)
- [Keys and mouse](docs/reference/keys.md)
- [Connections and windows](docs/reference/connections.md)
- [Server menu](docs/reference/server-menu.md)

**Explanation** (understand the design)
- [Architecture](docs/explanation/architecture.md)
- [How new windows are opened](docs/explanation/how-new-windows-open.md)

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Report security problems as described in [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE)
