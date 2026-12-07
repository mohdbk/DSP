using System.Data.Common;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using Dsp.Content.Application.Abstractions;
using ByteRange = Dsp.Content.Application.Abstractions.ByteRange;

namespace Dsp.Content.Infrastructure.Storage;

public sealed class ContentOptions
{
    public string Bucket { get; set; } = "dsp-content";

    /// <summary>Folder containing seed media ("hero/hero-01.mp4"…). Empty: walk up from the content root to find deploy/seed-media.</summary>
    public string SeedMediaPath { get; set; } = string.Empty;
}

/// <summary>S3-compatible media storage with ranged reads (video seeking) — SeaweedFS locally, any S3 store in production.</summary>
internal sealed class S3MediaStorage(IAmazonS3 s3, ContentOptions options) : IMediaStorage
{
    private volatile bool _bucketReady;

    public async Task UploadAsync(string key, Stream content, long size, string contentType, CancellationToken cancellationToken)
    {
        await EnsureBucketAsync(cancellationToken);
        await s3.PutObjectAsync(new PutObjectRequest
        {
            BucketName = options.Bucket,
            Key = key,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false,
            UseChunkEncoding = false,
        }, cancellationToken);
    }

    public async Task<Stream> OpenReadAsync(string key, ByteRange? range, CancellationToken cancellationToken)
    {
        var request = new GetObjectRequest { BucketName = options.Bucket, Key = key };
        if (range is { } r)
        {
            request.ByteRange = new Amazon.S3.Model.ByteRange(r.From, r.To);
        }

        var response = await s3.GetObjectAsync(request, cancellationToken);
        return new ResponseOwningStream(response); // streamed straight to the client; disposed with the stream
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken) =>
        s3.DeleteObjectAsync(options.Bucket, key, cancellationToken);

    private async Task EnsureBucketAsync(CancellationToken cancellationToken)
    {
        if (_bucketReady)
        {
            return;
        }

        if (!await AmazonS3Util.DoesS3BucketExistV2Async(s3, options.Bucket))
        {
            await s3.PutBucketAsync(new PutBucketRequest { BucketName = options.Bucket }, cancellationToken);
        }

        _bucketReady = true;
    }

    public static IAmazonS3 CreateClient(string connectionString)
    {
        var parts = new DbConnectionStringBuilder { ConnectionString = connectionString };
        string Get(string key, string fallback = "") => parts.TryGetValue(key, out var v) ? (string)v : fallback;
        return new AmazonS3Client(new BasicAWSCredentials(Get("AccessKey"), Get("SecretKey")), new AmazonS3Config
        {
            ServiceURL = Get("Endpoint"),
            ForcePathStyle = true,
            AuthenticationRegion = Get("Region", "us-east-1"),
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        });
    }

    /// <summary>Wraps the S3 response stream so the HTTP response is disposed together with it.</summary>
    private sealed class ResponseOwningStream(GetObjectResponse response) : Stream
    {
        private readonly Stream _inner = response.ResponseStream;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => response.ContentLength;
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => _inner.ReadAsync(buffer, cancellationToken);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => _inner.ReadAsync(buffer, offset, count, cancellationToken);
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
                response.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
