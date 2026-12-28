# Use the ssh test servers

Five small servers, `container-1` to `container-5`, run in Docker for testing ssh connections.

## Start

```sh
docker/ssh-lab/up.sh
```

## Connect

From your machine:

```sh
ssh -F docker/ssh-lab/ssh_config container-1
```

From one server to another:

```sh
ssh container-2
```

## Stop and remove

```sh
docker compose -f docker/ssh-lab/compose.yaml down
```

## Properties

- The user is `holo`. Only key authentication is allowed. `up.sh` creates the key in `docker/ssh-lab/keys/` on its first run; it is not committed.
- Ports 2201 to 2205 are bound to `127.0.0.1` only, so other machines cannot connect.
- The servers share one key and do not verify host keys. **Use them for testing only.**
