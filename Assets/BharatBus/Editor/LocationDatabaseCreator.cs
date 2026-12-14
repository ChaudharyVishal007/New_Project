using UnityEditor;
using UnityEngine;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Creates Assets/BharatBus/Resources/LocationDatabase.asset with Kangra playable and
    /// every other location locked as "Coming soon". Edit the asset afterwards to add thumbnails.
    /// </summary>
    public static class LocationDatabaseCreator
    {
        const string Folder = "Assets/BharatBus/Resources";
        const string PathAsset = Folder + "/LocationDatabase.asset";

        [MenuItem("Bharat Bus/Create Location Database")]
        static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<LocationDatabase>(PathAsset) &&
                !EditorUtility.DisplayDialog("Bharat Bus", "LocationDatabase already exists. Overwrite it?", "Overwrite", "Cancel")) return;

            if (!AssetDatabase.IsValidFolder("Assets/BharatBus")) AssetDatabase.CreateFolder("Assets", "BharatBus");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/BharatBus", "Resources");

            var db = ScriptableObject.CreateInstance<LocationDatabase>();
            const string HP = "Himachal Pradesh";

            // ---- the one playable map in version 1 ----
            Add(db, "hp_kangra", "Kangra", "कांगड़ा", HP, "HP_Kangra",
                "Dharamshala – Kangra – Nagrota Bagwan – Palampur – Baijnath. Tea gardens, Dhauladhar views and tight hill bends.",
                playable: true, difficulty: 3);

            // ---- the other 11 districts of Himachal Pradesh: locked, coming soon ----
            Add(db, "hp_shimla", "Shimla", "शिमला", HP, "HP_Shimla", "The capital's ridge roads and hairpins.", difficulty: 4);
            Add(db, "hp_kullu", "Kullu", "कुल्लू", HP, "HP_Kullu", "Beas valley to Manali.", difficulty: 4);
            Add(db, "hp_mandi", "Mandi", "मंडी", HP, "HP_Mandi", "Kiratpur – Mandi highway and the gateway to Kullu.", difficulty: 3);
            Add(db, "hp_chamba", "Chamba", "चंबा", HP, "HP_Chamba", "Ravi valley roads to Dalhousie and Khajjiar.", difficulty: 4);
            Add(db, "hp_hamirpur", "Hamirpur", "हमीरपुर", HP, "HP_Hamirpur", "Rolling low hills.", difficulty: 2);
            Add(db, "hp_una", "Una", "ऊना", HP, "HP_Una", "Plains border routes.", difficulty: 2);
            Add(db, "hp_bilaspur", "Bilaspur", "बिलासपुर", HP, "HP_Bilaspur", "Gobind Sagar lake shore roads.", difficulty: 2);
            Add(db, "hp_solan", "Solan", "सोलन", HP, "HP_Solan", "Kalka – Shimla highway climb.", difficulty: 3);
            Add(db, "hp_sirmaur", "Sirmaur", "सिरमौर", HP, "HP_Sirmaur", "Nahan and Paonta Sahib.", difficulty: 3);
            Add(db, "hp_kinnaur", "Kinnaur", "किन्नौर", HP, "HP_Kinnaur", "Cliff-cut roads along the Sutlej.", difficulty: 5);
            Add(db, "hp_lahaul_spiti", "Lahaul and Spiti", "लाहौल और स्पीति", HP, "HP_LahaulSpiti", "High-altitude passes.", difficulty: 5);

            // ---- other states: locked, coming later ----
            Add(db, "pb_punjab", "Punjab", "पंजाब", "Punjab", "PB_Main", "Pathankot – Amritsar plains.");
            Add(db, "uk_uttarakhand", "Uttarakhand", "उत्तराखंड", "Uttarakhand", "UK_Main", "Rishikesh – Char Dham hill roads.", difficulty: 4);
            Add(db, "dl_delhi", "Delhi NCR", "दिल्ली", "Delhi", "DL_Main", "City buses and ring roads.");
            Add(db, "rj_rajasthan", "Rajasthan", "राजस्थान", "Rajasthan", "RJ_Main", "Desert highways.");
            Add(db, "kl_kerala", "Kerala", "केरल", "Kerala", "KL_Main", "Ghat roads and coastal highways.", difficulty: 3);

            AssetDatabase.CreateAsset(db, PathAsset);
            AssetDatabase.SaveAssets();
            Selection.activeObject = db;
            EditorGUIUtility.PingObject(db);
            Debug.Log("LocationDatabase created: Kangra playable, all other locations locked (Coming soon).");
        }

        static void Add(LocationDatabase db, string id, string name, string hindi, string state, string scene, string desc, bool playable = false, int difficulty = 2)
        {
            db.locations.Add(new LocationDatabase.Location
            {
                id = id, displayName = name, hindiName = hindi, state = state, sceneName = scene,
                description = desc, unlockedByDefault = playable, comingSoon = !playable, unlockPrice = 0, difficulty = difficulty
            });
        }
    }
}
