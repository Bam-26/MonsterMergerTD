using UnityEngine;
using UnityEngine.UI;

public class TroopSlot : MonoBehaviour
{
    private Image slotImage; 
    private TroopData troopData;
    private ShopManager shopManager;

    private void Awake()
    {
        slotImage = GetComponent<Image>();
    }

    /// <summary>Gambar yang dipasang di Inspector pada slot ini (tanpa mengubah TroopData).</summary>
    public Sprite SlotSprite
    {
        get
        {
            if (slotImage == null) slotImage = GetComponent<Image>();
            return slotImage != null ? slotImage.sprite : null;
        }
    }

    public void Init(TroopData data, ShopManager shop)
    {
        troopData = data;
        shopManager = shop;

        // NOTE: dulu di sini `data.icon = slotImage.sprite;` — itu menulis ke asset TroopData
        // (ScriptableObject) sehingga icon troop ikut berubah di tempat lain, dan di filter rarity
        // icon troop bisa tertimpa gambar slot yang salah. Sekarang gambar slot dibaca lewat
        // SlotSprite oleh ShopManager tanpa mengubah data.

        // Ensures the instance exists in the manager's dictionary
        shopManager.GetOrCreateInstance(data);
    }

    public void OnClick()
    {
        if (AudioManager.Instance != null) 
            AudioManager.Instance.PlayButtonClick();
            
        // This is the line that triggers the info to show in the right panel
        shopManager.SelectTroop(this, troopData);
    }

    public void SetSelected(bool selected)
    {
        if (slotImage != null)
        {
            // Tints the slot yellow when selected, white when not
            slotImage.color = selected ? Color.yellow : Color.white;
        }
    }

    public void Refresh() { /* Optional logic here */ }
}