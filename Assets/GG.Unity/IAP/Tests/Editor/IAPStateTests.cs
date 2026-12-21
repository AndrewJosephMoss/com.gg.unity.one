// ***Claude created tests***
using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace GG.Unity.IAP.Tests
{
    /// <summary>
    /// Edit Mode tests for the enums and data types in IAPState.cs. Ordered most important first.
    /// </summary>
    public sealed class IAPStateTests
    {
        // Why: IAPProductType is saved as a number in IAPCatalogConfig assets. Reordering or inserting a value
        // would silently change the type of every product in existing catalogs.
        [Test]
        public void IAPProductType_SerializedValuesAreStable()
        {
            Assert.That((int)IAPProductType.Consumable, Is.EqualTo(0));
            Assert.That((int)IAPProductType.NonConsumable, Is.EqualTo(1));
            Assert.That((int)IAPProductType.Subscription, Is.EqualTo(2));
        }

        // Why: IAPService loops over ProductIds for every update, so a null list from a store adapter
        // must turn into an empty list rather than a NullReferenceException.
        [Test]
        public void PurchaseResult_NullProductIds_BecomesEmpty()
        {
            var result = new PurchaseResult(PurchaseStatus.Failed, null);

            Assert.That(result.ProductIds, Is.Not.Null);
            Assert.That(result.ProductIds, Is.Empty);
        }

        // Why: FromSingleId builds most results (NotReady, UnknownProduct, typical store updates).
        [Test]
        public void PurchaseResult_FromSingleId_WrapsIdAndKeepsDetails()
        {
            PurchaseResult result = PurchaseResult.FromSingleId(
                PurchaseStatus.Failed,
                "gems",
                "txn-1",
                "declined",
                PurchaseFailureKind.StoreError
            );

            Assert.That(result.Status, Is.EqualTo(PurchaseStatus.Failed));
            Assert.That(result.ProductIds, Is.EqualTo(new[] { "gems" }));
            Assert.That(result.TransactionId, Is.EqualTo("txn-1"));
            Assert.That(result.Error, Is.EqualTo("declined"));
            Assert.That(result.FailureKind, Is.EqualTo(PurchaseFailureKind.StoreError));
        }

        // Why: game code branches on IsSuccess, so it must be true for Success and nothing else.
        [Test]
        public void PurchaseResult_IsSuccess_OnlyForSuccessStatus()
        {
            foreach (PurchaseStatus status in Enum.GetValues(typeof(PurchaseStatus)))
            {
                var result = new PurchaseResult(status, null);
                Assert.That(result.IsSuccess, Is.EqualTo(status == PurchaseStatus.Success), status.ToString());
            }
        }

        // Why: game code uses IsUserCancelled to skip error popups, so it must match only a user cancel.
        [Test]
        public void PurchaseResult_IsUserCancelled_OnlyForUserCancelledKind()
        {
            foreach (PurchaseFailureKind kind in Enum.GetValues(typeof(PurchaseFailureKind)))
            {
                var result = new PurchaseResult(PurchaseStatus.Failed, null, failureKind: kind);
                Assert.That(
                    result.IsUserCancelled,
                    Is.EqualTo(kind == PurchaseFailureKind.UserCancelled),
                    kind.ToString()
                );
            }
        }

        // Why: ToString feeds purchase logs used to debug customer reports, so it must include every detail.
        [Test]
        public void PurchaseResult_ToString_IncludesAllDetails()
        {
            var result = new PurchaseResult(
                PurchaseStatus.Failed,
                new List<string> { "gems", "premium" },
                "txn-1",
                "declined",
                PurchaseFailureKind.StoreError
            );

            Assert.That(
                result.ToString(),
                Is.EqualTo("Failed (products: gems,premium, txn: txn-1, kind: StoreError, error: declined)")
            );
        }

        // Why: keeps log lines short when there's no failure kind or error.
        [Test]
        public void PurchaseResult_ToString_OmitsMissingDetails()
        {
            PurchaseResult result = PurchaseResult.FromSingleId(PurchaseStatus.Success, "gems");

            Assert.That(result.ToString(), Is.EqualTo("Success (products: gems, txn: -)"));
        }

        // Why: default(PurchaseResult) skips the constructor and leaves ProductIds null. Logging one
        // must not throw.
        [Test]
        public void PurchaseResult_Default_ToStringDoesNotThrow()
        {
            Assert.DoesNotThrow(() => default(PurchaseResult).ToString());
        }

        // Why: UI binds straight to ProductInfo, so a swapped constructor argument would show wrong prices.
        [Test]
        public void ProductInfo_StoresAllValues()
        {
            var info = new ProductInfo(
                "gems",
                IAPProductType.Consumable,
                "Gems",
                "A pile of gems",
                "$1.99",
                1.99m,
                "USD",
                true
            );

            Assert.That(info.Id, Is.EqualTo("gems"));
            Assert.That(info.Kind, Is.EqualTo(IAPProductType.Consumable));
            Assert.That(info.Title, Is.EqualTo("Gems"));
            Assert.That(info.Description, Is.EqualTo("A pile of gems"));
            Assert.That(info.LocalisedPrice, Is.EqualTo("$1.99"));
            Assert.That(info.Price, Is.EqualTo(1.99m));
            Assert.That(info.CurrencyCode, Is.EqualTo("USD"));
            Assert.That(info.AvailableToPurchase, Is.True);
        }

        // Why: low value, but it pins down that the optional arguments default to null as callers expect.
        [Test]
        public void ResultStructs_StoreValuesAndDefaultOptionalArgumentsToNull()
        {
            var owned = new List<string> { "premium" };
            var purchases = new FetchPurchasesResult(FetchStatus.Success, ownedProducts: owned);
            Assert.That(purchases.Status, Is.EqualTo(FetchStatus.Success));
            Assert.That(purchases.OwnedProducts, Is.SameAs(owned));
            Assert.That(purchases.DeferredProducts, Is.Null);
            Assert.That(purchases.Error, Is.Null);

            var products = new FetchProductsResult(FetchStatus.Failed, "timed out");
            Assert.That(products.Status, Is.EqualTo(FetchStatus.Failed));
            Assert.That(products.Error, Is.EqualTo("timed out"));
            Assert.That(products.PresentProducts, Is.Null);
            Assert.That(products.MissingProducts, Is.Null);

            var connect = new StoreConnectResult(ConnectStatus.Failed, "no billing");
            Assert.That(connect.Status, Is.EqualTo(ConnectStatus.Failed));
            Assert.That(connect.Error, Is.EqualTo("no billing"));
        }
    }
}
