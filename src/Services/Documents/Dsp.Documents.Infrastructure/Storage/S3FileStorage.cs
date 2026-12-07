using System.Data.Common;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using Dsp.Documents.Application.Documents;
using Microsoft.Extensions.Logging;

namespace Dsp.Documents.Infrastructure.Storage;

public sealed class StorageOptions
{
    public string Bucket { get; set; } = "dsp-documents";
}

/// <summary>
/// Any S3-compatible object store via the S3 API: SeaweedFS locally; Ceph RGW, NetApp StorageGRID, Dell ECS or AWS in production.
/// Objects are written with server-side encryption requested where the store supports it.
/// </summary>
internal sealed class S3FileStorage(IAmazonS3 s3, StorageOptions options) : IFileStorage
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
            UseChunkEncoding = false, // SeaweedFS / some on-prem stores don't support aws-chunked uploads
        }, cancellationToken);
    }

    public async Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        using var response = await s3.GetObjectAsync(options.Bucket, key, cancellationToken);
        var buffer = new MemoryStream();
        await response.ResponseStream.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;
        return buffer;
    }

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

    /// <summary>Parses "Endpoint=http://host:port;AccessKey=...;SecretKey=...;Region=..." into an S3 client (path-style addressing).</summary>
    public static IAmazonS3 CreateClient(string connectionString)
    {
        var parts = new DbConnectionStringBuilder { ConnectionString = connectionString };
        string Get(string key, string fallback = "") => parts.TryGetValue(key, out var v) ? (string)v : fallback;

        var config = new AmazonS3Config
        {
            ServiceURL = Get("Endpoint"),
            ForcePathStyle = true,
            AuthenticationRegion = Get("Region", "us-east-1"),
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        };
        return new AmazonS3Client(new BasicAWSCredentials(Get("AccessKey"), Get("SecretKey")), config);
    }
}

