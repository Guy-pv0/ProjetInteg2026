using Microsoft.JSInterop;

namespace ProjetInteg2026.Tests.Infrastructure;

/// <summary>
/// Remplace le sessionStorage du navigateur pour ProtectedSessionStorage :
/// les valeurs (deja chiffrees) sont gardees dans un dictionnaire.
/// </summary>
public sealed class FauxJSRuntime : IJSRuntime
{
    public Dictionary<string, string> Stockage { get; } = new();

    /// <summary>Simule un navigateur deconnecte ou un stockage illisible.</summary>
    public bool Indisponible { get; set; }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        if (Indisponible)
            throw new JSException("Stockage indisponible");

        var cle = (string)args![0]!;

        switch (identifier)
        {
            case "sessionStorage.setItem":
                Stockage[cle] = (string)args[1]!;
                break;

            case "sessionStorage.removeItem":
                Stockage.Remove(cle);
                break;

            case "sessionStorage.getItem":
                return Stockage.TryGetValue(cle, out var valeur)
                    ? new ValueTask<TValue>((TValue)(object)valeur)
                    : new ValueTask<TValue>(default(TValue)!);
        }

        return new ValueTask<TValue>(default(TValue)!);
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
        InvokeAsync<TValue>(identifier, args);
}
