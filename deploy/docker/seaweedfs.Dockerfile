# S3-compatible file storage (SeaweedFS, Apache-2.0) with the same settings as the local AppHost. Data lives in /data
# (mount a volume there). Reachable only on the private network; DSP signs requests with any key pair.
FROM chrislusf/seaweedfs:latest
CMD ["server", "-s3", "-dir=/data", "-volume.max=0", "-master.volumeSizeLimitMB=256"]
