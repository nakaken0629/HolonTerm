# Run the tests

The tests cover the terminal emulator, the PTY and the shell integration. They use the Mono that ships with Unity. Without Unity, install Mono (`brew install mono`) and the same script uses it. The tests run on macOS.

```sh
tests/run.sh
```

If Unity is installed somewhere else and you want to use its Mono, set `UNITY` to the path of `Unity.app`.

## Include real ssh connections

[Start the test servers](use-the-ssh-test-servers.md), then:

```sh
HOLONTERM_SSH_CONFIG="$PWD/docker/ssh-lab/ssh_config" tests/run.sh
```
