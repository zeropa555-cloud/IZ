// ============================================================================
// İZ · IZOwnerTransform.cs
// Mekanik: Sahibinin (owner) yönettiği NetworkTransform.
// Neden:   Kaçan oyuncunun hareketi sunucu onayı beklemeden akıcı olsun diye.
// ============================================================================

using Unity.Netcode.Components;

namespace IZ
{
    /// <summary>Konumu sahibi (kaçan oyuncu) belirler, diğer tarafa gönderir. Gecikmesiz, akıcı hareket için.</summary>
    public class IZOwnerTransform : NetworkTransform
    {
        protected override bool OnIsServerAuthoritative() => false;
    }
}
