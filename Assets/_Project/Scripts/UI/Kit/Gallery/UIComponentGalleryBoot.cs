using UnityEngine;

/// <summary>
/// Galeri sahnesinin tek nesnesi: Play'de bilesen galerisini kurar. Yalniz TempoBlade/UI/Bilesen Galerisi menusunun actigi
/// kayitsiz gecici sahnede bulunur; uretim sahnelerine eklenmez.
/// </summary>
public sealed class UIComponentGalleryBoot : MonoBehaviour
{
    public UIComponentGallery.Page startPage = UIComponentGallery.Page.Paneller;

    private void Start() => UIComponentGallery.Create(startPage);
}
