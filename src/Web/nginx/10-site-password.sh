#!/bin/sh
# Runs before nginx starts (/docker-entrypoint.d). With SITE_PASSWORD set, every page asks for it (HTTP basic auth, any
# user name); without it, the site is open (local Docker runs).
set -eu

# DNS server for looking up the gateway on each request (see default.conf.template).
ns=$(awk '/^nameserver/ { print $2; exit }' /etc/resolv.conf)
case "$ns" in *:*) ns="[$ns]" ;; esac
echo "resolver ${ns:-127.0.0.11} valid=10s;" > /etc/nginx/conf.d/resolver.conf

if [ -n "${SITE_PASSWORD:-}" ]; then
  htpasswd -bc /etc/nginx/.htpasswd "${SITE_USER:-dsp}" "$SITE_PASSWORD" >/dev/null 2>&1
  cat > /etc/nginx/conf.d/gate.conf <<'CONF'
map $http_authorization $dsp_gate { "~^Bearer " off; default "DSP preview"; }
map $http_authorization $dsp_gate_strict { default "DSP preview"; }
CONF
else
  : > /etc/nginx/.htpasswd
  cat > /etc/nginx/conf.d/gate.conf <<'CONF'
map $http_authorization $dsp_gate { default off; }
map $http_authorization $dsp_gate_strict { default off; }
CONF
fi
