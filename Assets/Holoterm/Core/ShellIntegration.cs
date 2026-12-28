using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace Holoterm.Core
{
    /// <summary>
    /// ローカルシェルに ssh / telnet のラッパー関数を入れる (zsh と bash)。
    /// 関数なので、対象は対話シェルで打ったコマンドだけ。git や scp には影響しない。
    /// </summary>
    public sealed class ShellIntegration
    {
        public string Token { get; }
        readonly string directory;

        public ShellIntegration(string directory)
        {
            this.directory = directory;
            var bytes = new byte[16];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            Token = BitConverter.ToString(bytes).Replace("-", "");

            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, ".zshenv"), ZshEnv);
            File.WriteAllText(Path.Combine(directory, "holoterm.zsh"), Zsh + Common);
            File.WriteAllText(Path.Combine(directory, "holoterm.bash"), Bash + Common);
        }

        public void Apply(Dictionary<string, string> env)
        {
            env["HOLOTERM_TOKEN"] = Token;
            env["HOLOTERM_DIR"] = directory;
            // zsh: 一時的に ZDOTDIR を差し替え、.zshenv の中で元に戻す
            if (env.TryGetValue("ZDOTDIR", out var original)) env["HOLOTERM_ZDOTDIR"] = original;
            env["ZDOTDIR"] = directory;
            // bash: 最初のプロンプトで読み込ませる
            env["PROMPT_COMMAND"] = "[ -n \"$HOLOTERM_DIR\" ] && . \"$HOLOTERM_DIR/holoterm.bash\"";
        }

        const string ZshEnv = @"if [[ -n ${HOLOTERM_ZDOTDIR+x} ]]; then
  export ZDOTDIR=$HOLOTERM_ZDOTDIR
  unset HOLOTERM_ZDOTDIR
else
  unset ZDOTDIR
fi
[[ -f ${ZDOTDIR:-$HOME}/.zshenv ]] && source ""${ZDOTDIR:-$HOME}/.zshenv""
[[ -o interactive ]] && source ""$HOLOTERM_DIR/holoterm.zsh""
unset PROMPT_COMMAND HOLOTERM_TOKEN HOLOTERM_DIR
";

        // ユーザーの設定がすべて読まれた後 (最初のプロンプト) に定義する
        const string Zsh = @"typeset -g _holoterm_token=$HOLOTERM_TOKEN
_holoterm_which() { whence -p $1 }
_holoterm_install() {
  precmd_functions=(${precmd_functions:#_holoterm_install})
  local c
  for c in ssh telnet; do
    if (( ! $+functions[$c] )) && whence -p $c >/dev/null; then
      functions[$c]=""_holoterm_run $c \""\$@\""""
    fi
  done
}
precmd_functions+=(_holoterm_install)
";

        const string Bash = @"_holoterm_token=$HOLOTERM_TOKEN
_holoterm_which() { type -P ""$1""; }
for _holoterm_c in ssh telnet; do
  if ! declare -F $_holoterm_c >/dev/null && type -P $_holoterm_c >/dev/null; then
    eval ""function $_holoterm_c { _holoterm_run $_holoterm_c \""\$@\""; }""
  fi
done
unset _holoterm_c PROMPT_COMMAND HOLOTERM_TOKEN HOLOTERM_DIR
";

        // holoterm に接続内容を通知し、子ウィンドウが閉じて返事が来るまで待つ
        const string Common = @"_holoterm_run() {
  local name=$1
  shift
  if [ ! -t 0 ] || [ ! -t 1 ]; then command $name ""$@""; return; fi
  local id=$RANDOM$RANDOM saved reply payload
  payload=$(printf '%s\0' ""$(_holoterm_which $name)"" ""$PWD"" ""$SSH_AUTH_SOCK"" ""$PATH"" ""$@"" | base64 | tr -d '\n')
  saved=$(stty -g)
  stty -echo
  printf '\033]7777;%s;%s;%s\007' ""$_holoterm_token"" ""$id"" ""$payload"" > /dev/tty
  while IFS= read -r reply; do
    case $reply in *holoterm:$id:*) break ;; esac
  done
  stty ""$saved""
  reply=${reply##*holoterm:$id:}
  case $reply in
    pass) command $name ""$@"" ;;
    *) return ""${reply:-1}"" ;;
  esac
}
";
    }
}
