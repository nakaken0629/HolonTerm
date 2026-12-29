# Security policy

## Reporting a vulnerability

Please do not open a public issue. Use **Report a vulnerability** on the repository's [Security tab](https://github.com/nakaken0629/HolonTerm/security/advisories/new).

Include the steps to reproduce and what an attacker could achieve. This is a personal project, so there is no guaranteed response time. Fixes are made on the `main` branch.

## What is especially relevant

HolonTerm loads shell functions on the servers you connect to, and lets those functions ask it to open new connections. Ways for output from a server to run commands on your machine, or to learn the secret that protects these requests, are of particular interest. The design is described in [How new windows are opened](docs/explanation/how-new-windows-open.md).
