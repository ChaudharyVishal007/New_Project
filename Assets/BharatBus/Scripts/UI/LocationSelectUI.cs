using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// Builds the location picker from the LocationDatabase: a row of state tabs and a grid of
    /// location cards. Kangra shows "PLAY"; everything else shows a lock and "Coming soon".
    /// </summary>
    public class LocationSelectUI : MonoBehaviour
    {
        public Transform tabParent;
        public Button tabPrefab;
        public Transform cardParent;          // with a GridLayoutGroup
        public LocationCard cardPrefab;
        public TMP_Text messageText;

        LocationDatabase db;
        string currentState;
        readonly List<GameObject> spawned = new List<GameObject>();

        void OnEnable()
        {
            db = LocationDatabase.Load();
            if (!db) return;
            BuildTabs();
            ShowState(db.States().Count > 0 ? db.States()[0] : "");
        }

        void BuildTabs()
        {
            if (!tabParent || !tabPrefab) return;
            foreach (Transform c in tabParent) Destroy(c.gameObject);
            foreach (var st in db.States())
            {
                var b = Instantiate(tabPrefab, tabParent);
                b.GetComponentInChildren<TMP_Text>().text = st;
                string captured = st;
                b.onClick.AddListener(() => ShowState(captured));
            }
        }

        public void ShowState(string state)
        {
            currentState = state;
            foreach (var g in spawned) Destroy(g);
            spawned.Clear();
            foreach (var loc in db.locations)
            {
                if (loc.state != state) continue;
                var card = Instantiate(cardPrefab, cardParent);
                card.Setup(loc, db, this);
                spawned.Add(card.gameObject);
            }
            if (messageText) messageText.text = "";
        }

        public void OnCardClicked(LocationDatabase.Location loc)
        {
            if (db.IsUnlocked(loc))
            {
                SaveData.Current.lastLocation = loc.id;
                SceneLoader.Load(loc.sceneName, $"{loc.displayName} · {loc.state}");
                return;
            }
            switch (db.TryUnlock(loc))
            {
                case LocationDatabase.UnlockResult.ComingSoon:
                    Say($"{loc.displayName} is coming in a future update. Kangra is open now!"); break;
                case LocationDatabase.UnlockResult.NotEnoughMoney:
                    Say($"You need {Compat.INR(loc.unlockPrice)} to unlock {loc.displayName}. Keep driving!"); break;
                case LocationDatabase.UnlockResult.Ok:
                    Say($"{loc.displayName} unlocked!"); ShowState(currentState); break;
            }
        }

        void Say(string m) { if (messageText) messageText.text = m; }
    }
}
