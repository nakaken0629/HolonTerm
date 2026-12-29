// Minimal PTY plugin for HolonTerm (macOS and Linux)
#include <errno.h>
#include <fcntl.h>
#include <signal.h>
#include <stdlib.h>
#include <sys/ioctl.h>
#include <sys/wait.h>
#include <unistd.h>
#ifdef __APPLE__
#include <util.h>
#else
#include <pty.h>
#endif

// Returns the master fd, or -1 on failure. After fork the child calls only async-signal-safe functions
int holonpty_spawn(const char *path, char *const argv[], char *const envp[],
                  const char *cwd, int cols, int rows, int *pid_out) {
    struct winsize ws = {.ws_row = rows, .ws_col = cols};
    int maxfd = getdtablesize();
    int master;
    pid_t pid = forkpty(&master, NULL, NULL, &ws);
    if (pid < 0) return -1;
    if (pid == 0) {
        for (int s = 1; s < NSIG; s++) signal(s, SIG_DFL);
        sigset_t empty;
        sigemptyset(&empty);
        sigprocmask(SIG_SETMASK, &empty, NULL);
        for (int fd = 3; fd < maxfd; fd++) close(fd);
        if (cwd && chdir(cwd) != 0) { /* the shell starts in the current directory */ }
        execve(path, argv, envp);
        _exit(127);
    }
    fcntl(master, F_SETFL, fcntl(master, F_GETFL) | O_NONBLOCK);
    fcntl(master, F_SETFD, FD_CLOEXEC);
    *pid_out = pid;
    return master;
}

// >0: bytes read / 0: no data / -1: disconnected
int holonpty_read(int fd, unsigned char *buf, int len) {
    ssize_t n = read(fd, buf, len);
    if (n > 0) return (int)n;
    if (n < 0 && (errno == EAGAIN || errno == EINTR)) return 0;
    return -1;
}

int holonpty_write(int fd, const unsigned char *buf, int len) {
    ssize_t n = write(fd, buf, len);
    if (n >= 0) return (int)n;
    return (errno == EAGAIN || errno == EINTR) ? 0 : -1;
}

int holonpty_resize(int fd, int cols, int rows) {
    struct winsize ws = {.ws_row = rows, .ws_col = cols};
    return ioctl(fd, TIOCSWINSZ, &ws);
}

// Returns the exit code (128 + number for signals). -1 if it has not exited yet
int holonpty_wait(int pid) {
    int status;
    pid_t r = waitpid(pid, &status, WNOHANG);
    if (r == 0) return -1;
    if (r < 0) return 0;
    return WIFEXITED(status) ? WEXITSTATUS(status) : 128 + WTERMSIG(status);
}

void holonpty_close(int fd, int pid) {
    close(fd);
    if (pid > 0) {
        kill(pid, SIGHUP);
        for (int i = 0; i < 50; i++) {
            if (waitpid(pid, NULL, WNOHANG) != 0) return;
            usleep(10000);
        }
        kill(pid, SIGKILL);
        waitpid(pid, NULL, 0);
    }
}
