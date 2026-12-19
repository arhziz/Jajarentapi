using Amazon.Runtime;
using Amazon.S3;
using JajaRent.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;

namespace JajaRent.UnitTests;

public class R2StorageTests
{
    private static AmazonS3Client Client() => new(new BasicAWSCredentials("test-access", "test-secret"),
        new AmazonS3Config { ServiceURL = "https://storage.example", AuthenticationRegion = "auto", ForcePathStyle = true });

    private static R2Options Options() => new()
    {
        Endpoint = "https://storage.example", AccessKey = "test-access", SecretKey = "test-secret",
        PrivateBucket = "private-test", ImageUrlMinutes = 15
    };

    [Fact]
    public async Task Single_bucket_signs_images_uploads_and_documents_with_separate_expirations()
    {
        using var client = Client();
        var storage = new CloudflareR2ImageStorageService(client, Options());
        var image = new Uri(storage.PublicUrl("photos/test image"));
        Assert.Equal("/private-test/photos/test%20image", image.AbsolutePath);
        var query = QueryHelpers.ParseQuery(image.Query);
        Assert.Equal("900", query["X-Amz-Expires"].ToString());
        Assert.False(string.IsNullOrEmpty(query["X-Amz-Signature"]));
        var document = new Uri(await storage.PrivateUrl("documents/test", default));
        Assert.Equal("/private-test/documents/test", document.AbsolutePath);
        Assert.Equal("180", QueryHelpers.ParseQuery(document.Query)["X-Amz-Expires"].ToString());
        var upload = new Uri(await storage.CreateUploadUrl("staging/test", "image/jpeg", false, DateTimeOffset.UtcNow.AddMinutes(5), default));
        Assert.Equal("/private-test/staging/test", upload.AbsolutePath);
        // No network or public-bucket copy is needed when approving a private image.
        await storage.PublishImage("photos/test", default);
    }

    [Fact]
    public async Task Documents_cannot_be_exposed_through_image_methods()
    {
        using var client = Client();
        var storage = new CloudflareR2ImageStorageService(client, Options());
        Assert.Throws<InvalidOperationException>(() => storage.PublicUrl("documents/private"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => storage.PublishImage("documents/private", default));
    }

    [Fact]
    public void Explicit_public_image_mode_preserves_existing_media_urls()
    {
        using var client = Client();
        var options = Options();
        options.UseSignedImageUrls = false;
        options.PublicMediaDomain = "https://media.example/";
        var storage = new CloudflareR2ImageStorageService(client, options);
        Assert.Equal("https://media.example/photos/test%20image", storage.PublicUrl("photos/test image"));
    }
}
