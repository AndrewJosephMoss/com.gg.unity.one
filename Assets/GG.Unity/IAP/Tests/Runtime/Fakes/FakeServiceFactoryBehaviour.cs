// ***Claude created tests***
using UnityEngine;

namespace GG.Unity.IAP.Tests
{
    /// <summary>Records what IAPServiceHost passes to the factory and hands back a <see cref="FakeIAPService"/>.</summary>
    public sealed class FakeServiceFactoryBehaviour : MonoBehaviour, IIAPServiceFactory
    {
        public int CreateCount { get; private set; }
        public IAPCatalogConfig LastCatalog { get; private set; }
        public IGrantHandler LastGrantHandler { get; private set; }
        public IAPSettings LastSettings { get; private set; }
        public FakeIAPService LastService { get; private set; }

        public IIAPService Create(IAPCatalogConfig catalog, IGrantHandler grantHandler, IAPSettings settings)
        {
            CreateCount++;
            LastCatalog = catalog;
            LastGrantHandler = grantHandler;
            LastSettings = settings;
            LastService = new FakeIAPService();
            return LastService;
        }
    }
}
