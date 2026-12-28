# ssh 接続テスト用コンテナ

ssh でログインできるだけのサーバーを 5 個 (`container-1` 〜 `container-5`) 起動する。

```sh
docker/ssh-lab/up.sh                                    # 起動
ssh -F docker/ssh-lab/ssh_config container-1            # 手元から接続
ssh container-2                                         # コンテナの中から別のコンテナへ
docker compose -f docker/ssh-lab/compose.yaml down      # 停止して削除
```

- ユーザーは `holo`。認証は鍵のみで、鍵は初回の `up.sh` が `keys/` に作る (git には含めない)
- 手元向けのポートは 127.0.0.1 の 2201 〜 2205 だけで、他の端末からは接続できない
- コンテナ同士は同じ鍵を共有し、ホスト鍵を検証しない。テスト専用で、本番では使わないこと
