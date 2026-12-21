namespace GG.Unity.IAP
{
    public interface IIAPServiceFactory
    {
        IIAPService Create(IAPCatalogConfig catalog, IGrantHandler grantHandler, IAPSettings settings);
    }
}