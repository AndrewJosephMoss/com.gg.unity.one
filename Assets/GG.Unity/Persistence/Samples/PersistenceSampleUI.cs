using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace GG.Unity.Persistence.Samples
{
    [RequireComponent(typeof(PersistenceSample))]
    public sealed class PersistenceSampleUI : MonoBehaviour
    {
        private const int VisibleMessages = 5;

        private readonly List<Text> slotLabels = new List<Text>();

        private PersistenceSample sample;

        private GameObject menu;
        private Button continueButton;
        private Button removeAdsButton;

        private GameObject game;
        private InputField nameField;
        private Text stats;
        private Button boosterButton;
        private Button startLevelButton;
        private Button finishLevelButton;

        private Text messages;

        private void Start()
        {
            sample = GetComponent<PersistenceSample>();

            Transform root = SampleUIBuilder.CreateScreen(transform);
            BuildMenu(root);
            BuildGame(root);
            messages = SampleUIBuilder.AddLabel(root, 14);

            sample.Refreshed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (sample != null) sample.Refreshed -= Refresh;
        }

        private void BuildMenu(Transform root)
        {
            Transform column = SampleUIBuilder.AddColumn(root);
            menu = column.gameObject;
            SampleUIBuilder.AddLabel(column, 22).text = "Save slots";

            for (int i = 1; i <= PersistenceSample.SlotCount; i++)
            {
                int slot = i;
                slotLabels.Add(SampleUIBuilder.AddLabel(column, 16));

                Transform row = SampleUIBuilder.AddRow(column);
                SampleUIBuilder.AddButton(row, "Open", () => sample.OpenSlot(slot));
                SampleUIBuilder.AddButton(row, "Delete", () => sample.DeleteSlot(slot));
                SampleUIBuilder.AddButton(row, "Damage", () => sample.DamageSlot(slot));
                SampleUIBuilder.AddButton(row, "Old save", () => sample.CreateVersion1Save(slot));
            }

            SampleUIBuilder.AddLabel(column, 16).text = "\nShared by all slots";
            Transform shared = SampleUIBuilder.AddRow(column);
            continueButton = SampleUIBuilder.AddButton(shared, "Continue last slot",
                () => sample.OpenSlot(sample.Shared.Data.lastSlot));
            removeAdsButton = SampleUIBuilder.AddButton(shared, "Buy \"remove ads\"", sample.BuyRemoveAds);
        }

        private void BuildGame(Transform root)
        {
            Transform column = SampleUIBuilder.AddColumn(root);
            game = column.gameObject;
            nameField = SampleUIBuilder.AddInputField(column, sample.Rename);
            stats = SampleUIBuilder.AddLabel(column, 16);

            Transform row = SampleUIBuilder.AddRow(column);
            SampleUIBuilder.AddButton(row, "Earn 50 coins", sample.EarnCoins);
            boosterButton = SampleUIBuilder.AddButton(row,
                "Buy bomb (" + PersistenceSample.BoosterPrice + ")", sample.BuyBooster);

            row = SampleUIBuilder.AddRow(column);
            SampleUIBuilder.AddButton(row, "Earn 1 coin, save later", sample.EarnCoinWithoutSaving);
            SampleUIBuilder.AddButton(row, "Save now", sample.SaveNow);

            row = SampleUIBuilder.AddRow(column);
            startLevelButton = SampleUIBuilder.AddButton(row, "Start level", sample.StartLevel);
            finishLevelButton = SampleUIBuilder.AddButton(row, "Finish level", sample.FinishLevel);

            row = SampleUIBuilder.AddRow(column);
            SampleUIBuilder.AddButton(row, "Reset progress", sample.ResetProgress);
            SampleUIBuilder.AddButton(row, "Back to slots", sample.CloseSlot);
        }

        private void Refresh()
        {
            bool playing = sample.Game != null;
            menu.SetActive(!playing);
            game.SetActive(playing);

            if (playing) RefreshGame(sample.Game);
            else RefreshMenu();

            messages.text = "\n" + string.Join("\n",
                sample.Messages.Skip(Math.Max(0, sample.Messages.Count - VisibleMessages)));
        }

        private void RefreshMenu()
        {
            for (int i = 0; i < slotLabels.Count; i++)
                slotLabels[i].text = "\nSlot " + (i + 1) + ": " + sample.DescribeSlot(i + 1);

            continueButton.interactable = sample.CanContinue;
            removeAdsButton.interactable = !sample.Shared.Data.adsRemoved;
        }

        private void RefreshGame(PersistentData<GameData> current)
        {
            GameData data = current.Data;
            DateTime? savedAt = current.Metadata.SavedAtUtc;

            nameField.text = current.Metadata.Name;
            stats.text = "Level " + data.level
                + "\nCoins: " + data.coins
                + "\nBombs: " + (data.boosters.TryGetValue("bomb", out int bombs) ? bombs : 0)
                + "\nAchievements: " + data.achievements.Count
                + "\nAds: " + (sample.Shared.Data.adsRemoved ? "removed" : "shown")
                + "\nLast saved: " + (savedAt == null ? "never" : savedAt.Value.ToLocalTime().ToString("T"));

            boosterButton.interactable = data.coins >= PersistenceSample.BoosterPrice;
            startLevelButton.interactable = current.AutoSave;
            finishLevelButton.interactable = !current.AutoSave;
        }
    }
}
