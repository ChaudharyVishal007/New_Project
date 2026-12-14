using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>One card in the location grid (prefab).</summary>
    public class LocationCard : MonoBehaviour
    {
        public Image thumbnail;
        public TMP_Text nameText, hindiText, descText, statusText;
        public GameObject lockOverlay, comingSoonBadge;
        public Image[] difficultyDots;
        public Button button;

        public void Setup(LocationDatabase.Location loc, LocationDatabase db, LocationSelectUI owner)
        {
            bool unlocked = db.IsUnlocked(loc);
            if (thumbnail && loc.thumbnail) thumbnail.sprite = loc.thumbnail;
            if (thumbnail) thumbnail.color = unlocked ? Color.white : new Color(0.45f, 0.45f, 0.45f);
            if (nameText) nameText.text = loc.displayName;
            if (hindiText) hindiText.text = loc.hindiName;   // needs a Devanagari-capable font, see README
            if (descText) descText.text = loc.description;
            if (lockOverlay) lockOverlay.SetActive(!unlocked);
            if (comingSoonBadge) comingSoonBadge.SetActive(loc.comingSoon);
            if (statusText) statusText.text = unlocked ? "PLAY" : loc.comingSoon ? "COMING SOON" : $"UNLOCK {Compat.INR(loc.unlockPrice)}";
            if (difficultyDots != null)
                for (int i = 0; i < difficultyDots.Length; i++)
                    difficultyDots[i].enabled = i < loc.difficulty;
            if (button)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => owner.OnCardClicked(loc));
            }
        }
    }
}
