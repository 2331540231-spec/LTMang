FROM debian:bookworm-slim
RUN apt-get update && apt-get install -y --no-install-recommends openssh-server ca-certificates && rm -rf /var/lib/apt/lists/* && useradd -m -u 1001 -d /home/vault -s /usr/sbin/nologin vault && mkdir -p /run/sshd /etc/ssh/authorized_keys /home/vault/files && chown root:root /home/vault && chmod 755 /home/vault
COPY sshd_config /etc/ssh/sshd_config
COPY entrypoint.sh /entrypoint.sh
RUN chmod 755 /entrypoint.sh
EXPOSE 22
ENTRYPOINT ["/entrypoint.sh"]
