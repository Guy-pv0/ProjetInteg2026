using System.ComponentModel.DataAnnotations;

namespace ProjetInteg2026.Models;

public static class ImageReference
{
    public const string UploadPathPrefix = "/uploads/activity-images/";

    public static bool IsValid(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        if (value.StartsWith(UploadPathPrefix, StringComparison.Ordinal))
        {
            var fileName = value[UploadPathPrefix.Length..];
            return fileName.Length == 36 &&
                   fileName.EndsWith(".jpg", StringComparison.Ordinal) &&
                   Guid.TryParseExact(fileName[..32], "N", out _)
                || fileName.Length == 36 &&
                   fileName.EndsWith(".png", StringComparison.Ordinal) &&
                   Guid.TryParseExact(fileName[..32], "N", out _)
                || fileName.Length == 37 &&
                   fileName.EndsWith(".webp", StringComparison.Ordinal) &&
                   Guid.TryParseExact(fileName[..32], "N", out _);
        }

        return Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
               uri.Scheme == Uri.UriSchemeHttps &&
               !string.IsNullOrWhiteSpace(uri.Host) &&
               string.IsNullOrEmpty(uri.UserInfo);
    }
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class ImageReferenceAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) =>
        value is null || string.IsNullOrWhiteSpace(value as string) ||
        ImageReference.IsValid(value as string);
}
