using System;
using System.Threading;
using System.Threading.Tasks;
using GG.Unity.UserInterface.Panels;
using UnityEngine;

namespace GG.Unity.Advertisement.Showcase
{
    /// <summary>
    /// Asks for consent with the game's own popup. Sits on the ads object, next to ConsentFlow.
    ///
    /// Good for a demo and for regions without special rules. For players in the EEA, the UK and
    /// Switzerland, Google only serves personalised ads if you ask through a consent platform it has
    /// certified, such as its own UMP. That takes another ConsentProvider, with ManagesOwnConsent on.
    /// </summary>
    public sealed class PanelConsentProvider : ConsentProvider
    {
        [SerializeField]
        private ConsentPanelDefinition panel;

        public override Task<bool?> RequestConsentAsync(CancellationToken cancellationToken) =>
            AskAsync(currentChoice: null, cancellationToken);

        public override Task<bool?> ChangeConsentAsync(CancellationToken cancellationToken) =>
            AskAsync(
                GetComponent<ConsentFlow>().Current.PersonalisedAdsAllowed,
                cancellationToken
            );

        private async Task<bool?> AskAsync(bool? currentChoice, CancellationToken cancellationToken)
        {
            // Looked up every time: this object outlives scenes, but the PanelManager doesn't.
            PanelManager manager = FindAnyObjectByType<PanelManager>();
            if (manager == null)
            {
                throw new InvalidOperationException(
                    "There is no PanelManager in the scene, so the player can't be asked for consent."
                );
            }

            try
            {
                // bool? tells "declined" from "closed without choosing".
                return await manager.Service.OpenAsync<bool?>(
                    panel,
                    new ConsentPanelArgs(currentChoice),
                    cancellationToken
                );
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return null; // the scene with the popup unloaded: not an answer
            }
        }
    }
}
