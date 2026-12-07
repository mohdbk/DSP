# HTML → PDF for certificates (Gotenberg, Apache-2.0), locked down as in the local AppHost: no JavaScript, and Chromium
# may only read its own temp files, so a certificate layout can never fetch or run anything.
FROM gotenberg/gotenberg:8
CMD ["gotenberg", "--chromium-disable-javascript=true", "--chromium-allow-list=^file:///tmp/.*", "--api-timeout=60s", "--log-level=warn"]
