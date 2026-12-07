# ClamAV with DSP's clamd settings (stream and scan limits that match the 200 MB upload limit). Build context: repo root.
FROM clamav/clamav:stable
COPY src/Aspire/Dsp.AppHost/clamav/clamd.conf /etc/clamav/clamd.conf
