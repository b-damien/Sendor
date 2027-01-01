using System.Security.Cryptography;

namespace Sendor.Api.Services;

// Permet de stocker le hash de mdp
public static class PasswordService
{
    // Tailles en octets. Le nombre d'itérations ralentit volontairement le calcul, pour gêner les attaques.
    private const int SaltSize = 16;
    private const int KeySize = 32;
    private const int Iterations = 100_000;

    // Utilisé à l'inscription. Renvoie "sel:hash", la valeur stockée dans User.PasswordHash.
    public static string HashPassword(string password)
    {
        // Sel aléatoire : deux mots de passe identiques donnent deux résultats différents.
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        // PBKDF2 : mélange le mot de passe et le sel, 100 000 fois.
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            KeySize);

        // Base64 : transforme les octets en texte, pour pouvoir les stocker.
        return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
    }

    // Utilisé à la connexion. Renvoie true si le mot de passe saisi est le bon.
    public static bool VerifyPassword(string password, string storedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(storedHash))
            return false;

        // Sépare le sel et le hash enregistrés.
        var parts = storedHash.Split(':', 2);
        if (parts.Length != 2)
        {
            // Temporaire : accepte les anciens mots de passe stockés en clair. À supprimer dès que possible.
            return storedHash == password;
        }

        try
        {
            byte[] salt = Convert.FromBase64String(parts[0]);
            byte[] expectedHash = Convert.FromBase64String(parts[1]);
            // Refait le même calcul avec le mot de passe saisi et le sel d'origine.
            byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                Iterations,
                HashAlgorithmName.SHA256,
                expectedHash.Length);

            // Fixe le délais pour éviter à un attaquant de connaitre la longeur de password
            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch (FormatException)
        {
            // Valeur en base illisible (Base64 invalide) : connexion refusée.
            return false;
        }
    }
}