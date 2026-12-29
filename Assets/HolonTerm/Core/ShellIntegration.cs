using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace HolonTerm.Core
{
    /// <summary>
    /// Adds ssh / telnet wrapper functions to the local shell (zsh and bash).
    /// Being functions, they only affect commands typed in an interactive shell, not git or scp.
    /// </summary>
    public sealed class ShellIntegration
    {
        public string Token { get; }
        readonly string directory;

        public ShellIntegration(string directory)
        {
            this.directory = directory;
            Token = NewToken();

            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, ".zshenv"), ZshEnv);
            File.WriteAllText(Path.Combine(directory, "holonterm.zsh"), Zsh + Common);
            File.WriteAllText(Path.Combine(directory, "holonterm.bash"), Bash + Common);
        }

        public static string NewToken()
        {
            var bytes = new byte[16];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return BitConverter.ToString(bytes).Replace("-", "");
        }

        /// <summary>
        /// The POSIX sh script run on the remote host. It installs the wrapper functions and opens a login shell.
        /// Supports sh / ash / dash / bash / zsh. Other shells are opened as they are.
        /// </summary>
        public static string Bootstrap(string token) =>
            RemoteHead + "_holonterm_token=" + token + "\n" + RemoteFunctions + Common + RemoteTail;

        // Temporary files are removed right after they are read. The secret never goes into the environment
        const string RemoteHead = @"d=$(mktemp -d ""${TMPDIR:-/tmp}/holonterm.XXXXXX"") || exec ""${SHELL:-/bin/sh}"" -l
[ -f /etc/motd ] && [ ! -f ""$HOME/.hushlogin"" ] && cat /etc/motd
cat > ""$d/rc"" <<'HOLONTERM_RC'
";

        const string RemoteFunctions = @"_holonterm_which() { echo ""$1""; }
";

        const string RemoteTail = @"for _holonterm_c in ssh telnet; do
  if command -v $_holonterm_c >/dev/null 2>&1; then
    eval ""$_holonterm_c() { _holonterm_run $_holonterm_c \""\$@\""; }""
  fi
done
unset _holonterm_c
HOLONTERM_RC
case ${SHELL##*/} in
  bash)
    cat > ""$d/bashrc"" <<HOLONTERM_BASH
[ -f /etc/profile ] && . /etc/profile
for f in ""\$HOME/.bash_profile"" ""\$HOME/.bash_login"" ""\$HOME/.profile""; do
  if [ -f ""\$f"" ]; then . ""\$f""; break; fi
done
. '$d/rc'
rm -rf '$d'
HOLONTERM_BASH
    exec ""$SHELL"" --rcfile ""$d/bashrc"" -i ;;
  zsh)
    cat > ""$d/.zshenv"" <<HOLONTERM_ZSH
if [ -n ""${ZDOTDIR+x}"" ]; then ZDOTDIR='${ZDOTDIR-}'; else unset ZDOTDIR; fi
[ -f ""\${ZDOTDIR:-\$HOME}/.zshenv"" ] && . ""\${ZDOTDIR:-\$HOME}/.zshenv""
_holonterm_install() {
  precmd_functions=(\${precmd_functions:#_holonterm_install})
  . '$d/rc'
  rm -rf '$d'
}
precmd_functions+=(_holonterm_install)
HOLONTERM_ZSH
    ZDOTDIR=$d exec ""$SHELL"" -l -i ;;
  sh|ash|dash|'')
    cat > ""$d/env"" <<HOLONTERM_SH
[ -n '${ENV-}' ] && [ -f '${ENV-}' ] && . '${ENV-}'
. '$d/rc'
rm -rf '$d'
unset ENV
HOLONTERM_SH
    ENV=$d/env exec ""${SHELL:-/bin/sh}"" -l -i ;;
  *)
    rm -rf ""$d""
    exec ""$SHELL"" -l ;;
esac
";

        public void Apply(Dictionary<string, string> env)
        {
            env["HOLONTERM_TOKEN"] = Token;
            env["HOLONTERM_DIR"] = directory;
            // zsh: swap ZDOTDIR temporarily and restore it inside .zshenv
            if (env.TryGetValue("ZDOTDIR", out var original)) env["HOLONTERM_ZDOTDIR"] = original;
            env["ZDOTDIR"] = directory;
            // bash: load it at the first prompt
            env["PROMPT_COMMAND"] = "[ -n \"$HOLONTERM_DIR\" ] && . \"$HOLONTERM_DIR/holonterm.bash\"";
        }

        const string ZshEnv = @"if [[ -n ${HOLONTERM_ZDOTDIR+x} ]]; then
  export ZDOTDIR=$HOLONTERM_ZDOTDIR
  unset HOLONTERM_ZDOTDIR
else
  unset ZDOTDIR
fi
[[ -f ${ZDOTDIR:-$HOME}/.zshenv ]] && source ""${ZDOTDIR:-$HOME}/.zshenv""
[[ -o interactive ]] && source ""$HOLONTERM_DIR/holonterm.zsh""
unset PROMPT_COMMAND HOLONTERM_TOKEN HOLONTERM_DIR
";

        // Define after all of the user's settings have been read (at the first prompt)
        const string Zsh = @"typeset -g _holonterm_token=$HOLONTERM_TOKEN
_holonterm_which() { whence -p $1 }
_holonterm_install() {
  precmd_functions=(${precmd_functions:#_holonterm_install})
  local c
  for c in ssh telnet; do
    if (( ! $+functions[$c] )) && whence -p $c >/dev/null; then
      functions[$c]=""_holonterm_run $c \""\$@\""""
    fi
  done
}
precmd_functions+=(_holonterm_install)
";

        const string Bash = @"_holonterm_token=$HOLONTERM_TOKEN
_holonterm_which() { type -P ""$1""; }
for _holonterm_c in ssh telnet; do
  if ! declare -F $_holonterm_c >/dev/null && type -P $_holonterm_c >/dev/null; then
    eval ""function $_holonterm_c { _holonterm_run $_holonterm_c \""\$@\""; }""
  fi
done
unset _holonterm_c PROMPT_COMMAND HOLONTERM_TOKEN HOLONTERM_DIR
";

        // Tell HolonTerm what to connect to, then wait until the child window closes and the reply arrives
        const string Common = @"_holonterm_is_background() {
  if [ -r /proc/self/stat ]; then
    local pid comm state ppid pgrp session tty tpgid rest
    read -r pid comm state ppid pgrp session tty tpgid rest < /proc/self/stat
    [ ""$pgrp"" != ""$tpgid"" ]
  else
    case $(sh -c 'ps -o stat= -p $$') in *+*|'') return 1 ;; esac
  fi
}
# Does this call open a shell? (reads the arguments the way SshCommandLine does)
_holonterm_opens_shell() {
  [ ""$1"" = ssh ] || return 0
  shift
  local arg flag dest= cmd= tty= skip=
  for arg; do
    if [ -n ""$skip"" ]; then skip=; continue; fi
    case $arg in
      --) ;;
      -?*)
        arg=${arg#-}
        while [ -n ""$arg"" ]; do
          flag=${arg%""${arg#?}""}
          arg=${arg#?}
          case $flag in
            [NfGVQOWTns]) return 1 ;;
            t) tty=1 ;;
            [bcDEeFIiJLlmopPRSw]) [ -n ""$arg"" ] || skip=1; break ;;
          esac
        done ;;
      *) if [ -z ""$dest"" ]; then dest=1; else cmd=1; break; fi ;;
    esac
  done
  [ -n ""$dest"" ] && { [ -z ""$cmd"" ] || [ -n ""$tty"" ]; }
}
_holonterm_run() {
  local name=$1
  shift
  if [ ! -t 0 ] || [ ! -t 1 ]; then command $name ""$@""; return; fi
  local id saved reply payload
  id=$$$(od -An -N4 -tu4 /dev/urandom | tr -d ' ')
  payload=$(printf '%s\0' ""$(_holonterm_which $name)"" ""$PWD"" ""$SSH_AUTH_SOCK"" ""$PATH"" ""$@"" | base64 | tr -d '\n')
  # In the background the terminal settings and the reply are out of reach, so only notify
  if _holonterm_is_background; then
    if _holonterm_opens_shell $name ""$@""; then
      # Split into pieces that each go out in one write. In one go, a prompt redraw lands in the middle
      printf '%s\n' ""$payload"" | fold -w 400 | while IFS= read -r reply; do
        printf '\033]7777;%s;%s;+;%s\007' ""$_holonterm_token"" ""$id"" ""$reply"" > /dev/tty
      done
      printf '\033]7777;%s;%s;bg\007' ""$_holonterm_token"" ""$id"" > /dev/tty
    else
      command $name ""$@""
    fi
    return
  fi
  saved=$(stty -g)
  stty -echo
  printf '\033]7777;%s;%s;%s\007' ""$_holonterm_token"" ""$id"" ""$payload"" > /dev/tty
  while IFS= read -r reply; do
    case $reply in *holonterm:$id:*) break ;; esac
  done
  stty ""$saved""
  reply=${reply##*holonterm:$id:}
  case $reply in
    pass) command $name ""$@"" ;;
    *) return ""${reply:-1}"" ;;
  esac
}
";
    }
}
