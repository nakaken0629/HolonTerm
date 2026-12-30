# How new windows are opened

A terminal emulator only sees bytes, so it cannot tell that `ssh` was typed in the shell. HolonTerm therefore integrates with the shell.

## The exchange

1. HolonTerm defines an `ssh` wrapper function in the interactive shell it starts. It does not rely on `PATH`, which login scripts reorder.
2. The wrapper reports the arguments to HolonTerm with a private OSC escape sequence and waits.
3. HolonTerm opens a child window and runs the real `ssh` in its PTY.
4. When that ends, HolonTerm closes the window and sends the exit status back to the wrapper.

The wrapper skips this and runs `ssh` directly when the destination is the same machine. It decides that itself, because only it runs on the machine in question: HolonTerm does not know the name of a connected server. It reads `ssh -G` so that aliases in the config file are resolved the way `ssh` resolves them.

## Trust

Server output also reaches the terminal, and must not be able to start commands on your machine. Each notice carries a secret known only to the shell that HolonTerm set up; notices without it are ignored.

## Several hops

The command that opens a connection also loads the wrappers on the remote host, with a new secret for every connection. When such a wrapper reports a further `ssh`, the local `ssh` still gets only the arguments of the first hop. The later hops are quoted and run on the intermediate server, so nothing received from a remote host becomes an argument of a local command.

## Background connections

A background job may not change terminal settings or read the reply, so the wrapper only reports and returns. The report is sent in short pieces: the shell may redraw its prompt at the same moment, and one long write could be split by it.

While a foreground connection is open, the calling shell is waiting for the reply. Keys typed there would be swallowed and `Ctrl+C` would break the waiting, which is why that window is read only.
