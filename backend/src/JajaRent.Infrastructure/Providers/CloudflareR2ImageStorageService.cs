using Amazon.S3;
using Amazon.S3.Model;
using JajaRent.Application;

namespace JajaRent.Infrastructure;

public sealed class R2Options
{
    public bool UseSignedImageUrls { get; set; } = true;
    public int ImageUrlMinutes { get; set; } = 15;
    public string Endpoint { get; set; } = "";
    public string AccessKey { get; set; } = "";
    public string SecretKey { get; set; } = "";
    public string ImageBucket { get; set; } = "";
    public string PrivateBucket { get; set; } = "";
    public string PublicMediaDomain { get; set; } = "";
}

public sealed class CloudflareR2ImageStorageService(IAmazonS3 s3, R2Options options)
    : IImageStorageService
{
    private void Configured()
    {
        if (string.IsNullOrEmpty(options.PrivateBucket) || string.IsNullOrEmpty(options.AccessKey))
            throw new ApiException(503, "Object storage is not configured.");
    }

    public Task<string> CreateUploadUrl(
        string key,
        string contentType,
        bool document,
        DateTimeOffset expiresAt,
        CancellationToken ct
    )
    {
        Configured();
        return s3.GetPreSignedURLAsync(
            new GetPreSignedUrlRequest
            {
                BucketName = options.PrivateBucket,
                Key = key,
                Verb = HttpVerb.PUT,
                ContentType = contentType,
                Expires = expiresAt.UtcDateTime,
            }
        );
    }

    public async Task<StoredObject?> Inspect(string key, bool document, CancellationToken ct)
    {
        Configured();
        try
        {
            var result = await s3.GetObjectMetadataAsync(options.PrivateBucket, key, ct);
            return new(result.ContentLength, result.Headers.ContentType, result.ETag);
        }
        catch (AmazonS3Exception e) when (e.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<string> FinalizeUpload(
        string key,
        bool document,
        string etag,
        CancellationToken ct
    )
    {
        Configured();
        var final = (document ? "documents/" : "photos/") + Guid.NewGuid().ToString("N");
        await s3.CopyObjectAsync(
            new CopyObjectRequest
            {
                SourceBucket = options.PrivateBucket,
                SourceKey = key,
                DestinationBucket = options.PrivateBucket,
                DestinationKey = final,
                ETagToMatch = etag,
            },
            ct
        );
        return final;
    }

    public async Task PublishImage(string key, CancellationToken ct)
    {
        Configured();
        EnsureImageKey(key);
        if (options.UseSignedImageUrls)
            return;
        await s3.CopyObjectAsync(
            new CopyObjectRequest
            {
                SourceBucket = options.PrivateBucket,
                SourceKey = key,
                DestinationBucket = options.ImageBucket,
                DestinationKey = key,
            },
            ct
        );
    }

    public Task<string> PrivateUrl(string key, CancellationToken ct)
    {
        Configured();
        return s3.GetPreSignedURLAsync(
            new GetPreSignedUrlRequest
            {
                BucketName = options.PrivateBucket,
                Key = key,
                Verb = HttpVerb.GET,
                Expires = DateTime.UtcNow.AddMinutes(3),
            }
        );
    }

    public string PublicUrl(string key)
    {
        Configured();
        EnsureImageKey(key);
        if (options.UseSignedImageUrls)
            return s3.GetPreSignedURL(new GetPreSignedUrlRequest
            {
                BucketName = options.PrivateBucket,
                Key = key,
                Verb = HttpVerb.GET,
                Expires = DateTime.UtcNow.AddMinutes(options.ImageUrlMinutes),
            });
        return options.PublicMediaDomain.TrimEnd('/')
            + "/"
            + string.Join('/', key.Split('/').Select(Uri.EscapeDataString));
    }

    private static void EnsureImageKey(string key)
    {
        if (!key.StartsWith("photos/", StringComparison.Ordinal))
            throw new InvalidOperationException("Only finalized photos can be exposed as listing images.");
    }
}
