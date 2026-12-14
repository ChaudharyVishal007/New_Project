using TMPro;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Garage screen in the main menu: a showroom bus on a turntable, livery picker,
    /// and a button that opens the custom-livery folder instructions.
    /// </summary>
    public class GarageUI : MonoBehaviour
    {
        public LiveryLoader showroomBus;
        public Transform turntable;
        public float spinSpeed = 12f;
        public TMP_Text liveryNameText, folderHintText;

        void OnEnable()
        {
            if (showroomBus) { showroomBus.Reload(); showroomBus.Apply(SaveData.Current.selectedLivery); }
            if (folderHintText) folderHintText.text = "Add your own liveries (PNG) to:\n" + LiveryLoader.Folder;
            Refresh();
        }

        void Update() { if (turntable) turntable.Rotate(0, spinSpeed * Time.deltaTime, 0); }

        public void Next() { if (showroomBus) showroomBus.Next(); Refresh(); }
        public void Previous() { if (showroomBus) showroomBus.Previous(); Refresh(); }

        void Refresh()
        {
            if (liveryNameText && showroomBus) liveryNameText.text = $"{showroomBus.CurrentName}  ({SaveData.Current.selectedLivery + 1}/{Mathf.Max(1, showroomBus.Count)})";
            SaveData.Save();
        }
    }
}
