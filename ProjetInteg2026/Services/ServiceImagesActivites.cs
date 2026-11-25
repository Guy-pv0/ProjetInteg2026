using Microsoft.AspNetCore.Components.Forms;
using ProjetInteg2026.Models;

namespace ProjetInteg2026.Services;

public sealed class ServiceImagesActivites
{
    public const long TailleMaxOctets = 5 * 1024 * 1024;

    private readonly string _repertoire;

    public ServiceImagesActivites(IWebHostEnvironment environnement)
    {
        var racineWeb = environnement.WebRootPath ??
                        Path.Combine(environnement.ContentRootPath, "wwwroot");
        _repertoire = Path.Combine(racineWeb, "uploads", "activity-images");
    }

    public async Task<string> EnregistrerAsync(IBrowserFile fichier)
    {
        if (fichier.Size <= 0 || fichier.Size > TailleMaxOctets)
            throw new InvalidDataException("La photo doit faire au maximum 5 Mo.");

        await using var source = fichier.OpenReadStream(TailleMaxOctets);
        var entete = new byte[12];
        var longueurEntete = 0;
        while (longueurEntete < entete.Length)
        {
            var lus = await source.ReadAsync(entete.AsMemory(longueurEntete));
            if (lus == 0)
                break;
            longueurEntete += lus;
        }

        var extension = DetecterExtension(entete, longueurEntete);
        if (extension is null)
            throw new InvalidDataException("Format de photo non accepté.");

        Directory.CreateDirectory(_repertoire);
        var nomFichier = $"{Guid.NewGuid():N}{extension}";
        var chemin = Path.Combine(_repertoire, nomFichier);

        try
        {
            await using var destination = new FileStream(
                chemin,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true);
            await destination.WriteAsync(entete.AsMemory(0, longueurEntete));
            await source.CopyToAsync(destination);
        }
        catch
        {
            if (File.Exists(chemin))
                File.Delete(chemin);
            throw;
        }

        return $"{ImageReference.UploadPathPrefix}{nomFichier}";
    }

    private static string? DetecterExtension(byte[] entete, int longueur)
    {
        if (longueur >= 8 &&
            entete.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            return ".png";

        if (longueur >= 3 && entete[0] == 0xFF && entete[1] == 0xD8 && entete[2] == 0xFF)
            return ".jpg";

        if (longueur >= 12 &&
            entete.AsSpan(0, 4).SequenceEqual("RIFF"u8) &&
            entete.AsSpan(8, 4).SequenceEqual("WEBP"u8))
            return ".webp";

        return null;
    }
}
