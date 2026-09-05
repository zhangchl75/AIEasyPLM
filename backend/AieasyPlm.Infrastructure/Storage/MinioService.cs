using AieasyPlm.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Minio;
using Minio.DataModel.Args;
using Minio.Exceptions;

namespace AieasyPlm.Infrastructure.Storage;

public class MinioService : IMinioService
{
    private readonly IMinioClient _client;
    private readonly string _bucket;

    public MinioService(IConfiguration configuration)
    {
        var endpoint = configuration["Minio:Endpoint"] ?? "127.0.0.1:9000";
        var accessKey = configuration["Minio:AccessKey"] ?? "";
        var secretKey = configuration["Minio:SecretKey"] ?? "";
        _bucket = configuration["Minio:Bucket"] ?? "aieasyplm";

        var useSsl = bool.TryParse(configuration["Minio:UseSsl"], out var ssl) && ssl;

        _client = new MinioClient()
            .WithEndpoint(endpoint)
            .WithCredentials(accessKey, secretKey)
            .WithSSL(useSsl)
            .Build();
    }

    public async Task EnsureBucketExistsAsync()
    {
        try
        {
            var found = await _client.BucketExistsAsync(
                new BucketExistsArgs().WithBucket(_bucket));
            if (!found)
            {
                await _client.MakeBucketAsync(
                    new MakeBucketArgs().WithBucket(_bucket));
            }
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"MinIO bucket '{_bucket}' initialization failed: {ex.Message}", ex);
        }
    }

    public async Task<string> GetPresignedUploadUrlAsync(string objectName, int expirySeconds = 900)
    {
        await EnsureBucketExistsAsync();

        var args = new PresignedPutObjectArgs()
            .WithBucket(_bucket)
            .WithObject(objectName)
            .WithExpiry(expirySeconds);

        return await _client.PresignedPutObjectAsync(args);
    }

    public async Task<List<UploadUrlEntry>> GetPresignedUploadUrlsAsync(
        List<string> objectNames, int expirySeconds = 900)
    {
        await EnsureBucketExistsAsync();
        var expiresAt = DateTime.UtcNow.AddSeconds(expirySeconds);
        var results = new List<UploadUrlEntry>();

        foreach (var name in objectNames)
        {
            var objectName = $"{Guid.NewGuid():N}_{name}";
            var url = await GetPresignedUploadUrlAsync(objectName, expirySeconds);
            results.Add(new UploadUrlEntry
            {
                FileName = name,
                UploadUrl = url,
                ObjectName = objectName,
                Bucket = _bucket,
                ExpiresAt = expiresAt
            });
        }

        return results;
    }

    public async Task UploadAsync(string objectName, Stream data, string contentType, long size)
    {
        await EnsureBucketExistsAsync();

        var args = new PutObjectArgs()
            .WithBucket(_bucket)
            .WithObject(objectName)
            .WithStreamData(data)
            .WithObjectSize(size)
            .WithContentType(contentType);

        await _client.PutObjectAsync(args);
    }

    public async Task<(Stream Data, string ContentType, long Size)> DownloadAsync(string objectName)
    {
        var ms = new MemoryStream();
        var statArgs = new StatObjectArgs()
            .WithBucket(_bucket)
            .WithObject(objectName);
        var stat = await _client.StatObjectAsync(statArgs);

        var getArgs = new GetObjectArgs()
            .WithBucket(_bucket)
            .WithObject(objectName)
            .WithCallbackStream(s =>
            {
                s.CopyTo(ms);
                ms.Position = 0;
            });

        await _client.GetObjectAsync(getArgs);
        return (ms, stat.ContentType, stat.Size);
    }

    public async Task<string> GetPresignedDownloadUrlAsync(string objectName, int expirySeconds = 3600)
    {
        var args = new PresignedGetObjectArgs()
            .WithBucket(_bucket)
            .WithObject(objectName)
            .WithExpiry(expirySeconds);

        return await _client.PresignedGetObjectAsync(args);
    }

    public async Task DeleteAsync(string objectName)
    {
        try
        {
            var args = new RemoveObjectArgs()
                .WithBucket(_bucket)
                .WithObject(objectName);
            await _client.RemoveObjectAsync(args);
        }
        catch (ObjectNotFoundException)
        {
            // 文件不存在，视为删除成功
        }
    }

    public async Task<bool> ExistsAsync(string objectName)
    {
        try
        {
            var args = new StatObjectArgs()
                .WithBucket(_bucket)
                .WithObject(objectName);
            await _client.StatObjectAsync(args);
            return true;
        }
        catch (ObjectNotFoundException)
        {
            return false;
        }
    }
}
