# A minimal server whose only purpose is testing ssh connections
FROM alpine:3.22
# Key authentication only, no passwords ("*" disables the password without locking the account)
RUN mkdir -p /etc/ssh/sshd_config.d \
 && apk add --no-cache openssh-server openssh-client \
 && adduser -D -s /bin/sh holo \
 && echo 'holo:*' | chpasswd -e \
 && printf '%s\n' 'PasswordAuthentication no' 'KbdInteractiveAuthentication no' 'PermitRootLogin no' 'AllowUsers holo' >> /etc/ssh/sshd_config.d/lab.conf \
 && sed -i '1i Include /etc/ssh/sshd_config.d/*.conf' /etc/ssh/sshd_config
COPY entrypoint.sh /entrypoint.sh
EXPOSE 22
CMD ["/bin/sh", "/entrypoint.sh"]
