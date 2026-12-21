// ***Claude created tests***
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using GG.Unity.Timers;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GG.Unity.IAP.Tests
{
    /// <summary>
    /// Edit Mode tests for <see cref="IAPService"/>, driven through fake store services and a fake retry timer.
    /// Tests are ordered most important first. The Test Runner window lists them alphabetically.
    /// </summary>
    public sealed class IAPServiceTests
    {
        private const string Gems = "gems"; // Consumable
        private const string Premium = "premium"; // Non-consumable
        private const string Vip = "vip"; // Subscription
        private const string Retired = "retired"; // In the store, but not available to purchase
        private const string NotInStore = "not_in_store";
        private const string SubscriberThrewPattern = "subscriber threw";

        private SynchronizationContext previousContext;
        private List<string> callLog;
        private FakeStoreService store;
        private FakeProductService productService;
        private FakePurchasingService purchasing;
        private IAPSettings settings;
        private FakeBackOffTimer timer;
        private IAPService service;
        private List<IAPState> states;
        private List<PurchaseResult> purchaseResults;
        private int productsChangedCount;

        [SetUp]
        public void SetUp()
        {
            // With no SynchronizationContext, await continuations run inline when a fake task completes,
            // so each test runs synchronously without pumping the editor loop.
            previousContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);

            callLog = new List<string>();
            store = new FakeStoreService(callLog);
            productService = new FakeProductService(callLog);
            purchasing = new FakePurchasingService(callLog);

            productService.ProductList.Add(Product(Gems, IAPProductType.Consumable));
            productService.ProductList.Add(Product(Premium, IAPProductType.NonConsumable));
            productService.ProductList.Add(Product(Vip, IAPProductType.Subscription));
            productService.ProductList.Add(
                Product(Retired, IAPProductType.NonConsumable, availableToPurchase: false)
            );

            settings = new IAPSettings();
            timer = null;
            service = null;
            states = new List<IAPState>();
            purchaseResults = new List<PurchaseResult>();
            productsChangedCount = 0;
        }

        [TearDown]
        public void TearDown()
        {
            service?.Dispose();
            service = null;
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }

        // ==================================================================================
        // 1. Purchase outcomes: what the player paid for and what they own
        // ==================================================================================

        // Why: if a paid non-consumable doesn't show as owned, players buy it twice or report it as lost.
        [Test]
        public void Success_ForNonConsumable_MarksProductOwned()
        {
            CreateReadyService();
            service.Purchase(Premium);

            StoreReports(PurchaseStatus.Success, Premium);

            Assert.That(service.IsOwned(Premium), Is.True);
            Assert.That(service.GetProductState(Premium), Is.EqualTo(ProductState.Owned));
        }

        // Why: consumables (coins, gems) must go back to Available, or players can only ever buy them once.
        [Test]
        public void Success_ForConsumable_IsNotOwnedAndCanBeBoughtAgain()
        {
            CreateReadyService();
            service.Purchase(Gems);
            StoreReports(PurchaseStatus.Success, Gems);

            Assert.That(service.IsOwned(Gems), Is.False);
            Assert.That(service.GetProductState(Gems), Is.EqualTo(ProductState.Available));

            service.Purchase(Gems);
            Assert.That(purchasing.PurchaseCalls, Is.EqualTo(new[] { Gems, Gems }));
        }

        // Why: the player has paid but the item wasn't granted or the order wasn't confirmed. The store
        // redelivers the order, so the product must stay Processing. Showing it as buyable invites a second charge.
        [TestCase(PurchaseFailureKind.GrantFailed)]
        [TestCase(PurchaseFailureKind.ConfirmationFailed)]
        public void GrantOrConfirmationFailure_KeepsProductProcessing(PurchaseFailureKind failureKind)
        {
            CreateReadyService();
            service.Purchase(Gems);
            StoreReports(PurchaseStatus.Processing, Gems);

            StoreReports(PurchaseStatus.Failed, Gems, failureKind);

            Assert.That(service.GetProductState(Gems), Is.EqualTo(ProductState.Processing));
        }

        // Why: orders left pending from an earlier session are redelivered while purchases are fetched.
        // The service must already be listening by then, or a paid order never reaches the game.
        [Test]
        public void PendingOrderRedeliveredDuringInitialisation_IsForwarded()
        {
            purchasing.OnFetch = _ =>
            {
                purchasing.RaisePurchaseUpdated(
                    PurchaseResult.FromSingleId(PurchaseStatus.Success, Gems, "txn-from-last-session")
                );
                return Task.FromResult(new FetchPurchasesResult(FetchStatus.Success));
            };

            CreateReadyService();

            Assert.That(purchaseResults, Has.Count.EqualTo(1));
            Assert.That(purchaseResults[0].Status, Is.EqualTo(PurchaseStatus.Success));
            Assert.That(purchaseResults[0].ProductIds, Is.EqualTo(new[] { Gems }));
        }

        // Why: a double tap on a Buy button must not open two store purchase flows.
        [Test]
        public void Purchase_WhileAlreadyPurchasing_DoesNotStartSecondStorePurchase()
        {
            CreateReadyService();

            service.Purchase(Gems);
            service.Purchase(Gems);

            Assert.That(purchasing.PurchaseCalls, Is.EqualTo(new[] { Gems }));
        }

        // Why: buying before the store is ready must fail cleanly, with a result the UI can show.
        [Test]
        public void Purchase_WhenNotReady_ReportsNotReadyWithoutCallingStore()
        {
            CreateService();

            service.Purchase(Gems);

            Assert.That(purchasing.PurchaseCalls, Is.Empty);
            Assert.That(purchaseResults, Has.Count.EqualTo(1));
            Assert.That(purchaseResults[0].Status, Is.EqualTo(PurchaseStatus.NotReady));
            Assert.That(purchaseResults[0].ProductIds, Is.EqualTo(new[] { Gems }));
            Assert.That(purchaseResults[0].Error, Is.Not.Null.And.Not.Empty);
        }

        // Why: a typo in a product id, or a product the store doesn't offer, must never reach the purchase flow.
        [TestCase(NotInStore)]
        [TestCase(Retired)]
        public void Purchase_UnknownOrUnavailableProduct_ReportsUnknownProductWithoutCallingStore(
            string productId
        )
        {
            CreateReadyService();

            service.Purchase(productId);

            Assert.That(purchasing.PurchaseCalls, Is.Empty);
            Assert.That(purchaseResults, Has.Count.EqualTo(1));
            Assert.That(purchaseResults[0].Status, Is.EqualTo(PurchaseStatus.UnknownProduct));
            Assert.That(purchaseResults[0].ProductIds, Is.EqualTo(new[] { productId }));
        }

        // Why: the normal path. The store is asked to buy and the UI is told to show a busy state.
        [Test]
        public void Purchase_AvailableProduct_MarksPurchasingAndCallsStore()
        {
            CreateReadyService();
            int changesBefore = productsChangedCount;

            service.Purchase(Premium);

            Assert.That(purchasing.PurchaseCalls, Is.EqualTo(new[] { Premium }));
            Assert.That(service.GetProductState(Premium), Is.EqualTo(ProductState.Purchasing));
            Assert.That(productsChangedCount, Is.GreaterThan(changesBefore));
        }

        // Why: after a cancel, a store error or a rejected order, the player must be able to try again.
        [TestCase(PurchaseFailureKind.UserCancelled)]
        [TestCase(PurchaseFailureKind.StoreError)]
        [TestCase(PurchaseFailureKind.InvalidOrder)]
        public void OtherFailures_ReturnProductToAvailable(PurchaseFailureKind failureKind)
        {
            CreateReadyService();
            service.Purchase(Premium);
            StoreReports(PurchaseStatus.Processing, Premium);

            StoreReports(PurchaseStatus.Failed, Premium, failureKind);

            Assert.That(service.GetProductState(Premium), Is.EqualTo(ProductState.Available));
            Assert.That(service.IsOwned(Premium), Is.False);
        }

        // Why: Ask to Buy and slow payment methods defer the order. The product must show as waiting,
        // then become owned once the order is approved.
        [Test]
        public void Deferred_ShowsDeferred_ThenApprovalMarksOwned()
        {
            CreateReadyService();
            service.Purchase(Premium);

            StoreReports(PurchaseStatus.Deferred, Premium);
            Assert.That(service.GetProductState(Premium), Is.EqualTo(ProductState.Deferred));

            StoreReports(PurchaseStatus.Success, Premium);
            Assert.That(service.GetProductState(Premium), Is.EqualTo(ProductState.Owned));
        }

        // Why: IIAPService promises that state is updated before PurchaseUpdated is raised, and UI handlers rely on it.
        [Test]
        public void PurchaseUpdated_IsRaisedAfterStateIsUpdated()
        {
            CreateReadyService();
            ProductState stateSeenByHandler = ProductState.Unavailable;
            service.PurchaseUpdated += _ => stateSeenByHandler = service.GetProductState(Premium);
            service.Purchase(Premium);

            StoreReports(PurchaseStatus.Success, Premium);

            Assert.That(stateSeenByHandler, Is.EqualTo(ProductState.Owned));
        }

        // Why: orders not started through Purchase (an Ask to Buy approval, an App Store promoted purchase)
        // must still be applied and reach the game.
        [Test]
        public void UnsolicitedSuccess_IsAppliedAndForwarded()
        {
            CreateReadyService();

            StoreReports(PurchaseStatus.Success, Premium);

            Assert.That(service.IsOwned(Premium), Is.True);
            Assert.That(purchaseResults, Has.Count.EqualTo(1));
        }

        // Why: one order can contain several products (bundles), and every one of them must be updated.
        [Test]
        public void MultiProductOrder_UpdatesEveryProduct()
        {
            CreateReadyService();

            purchasing.RaisePurchaseUpdated(
                new PurchaseResult(PurchaseStatus.Success, new[] { Premium, Vip }, "txn-bundle")
            );

            Assert.That(service.IsOwned(Premium), Is.True);
            Assert.That(service.IsOwned(Vip), Is.True);
        }

        // Why: makes bad ids fail loudly at the call site instead of turning into a confusing store result.
        [TestCase(null)]
        [TestCase("")]
        public void Purchase_NullOrEmptyId_Throws(string productId)
        {
            CreateReadyService();

            Assert.Throws<ArgumentException>(() => service.Purchase(productId));
        }

        // ==================================================================================
        // 2. Ownership restore and refresh
        // ==================================================================================

        // Why: restores non-consumables and subscriptions on a fresh install or a new device.
        [Test]
        public void Initialise_RestoresOwnedAndDeferredProducts()
        {
            purchasing.Owned.Add(Premium);
            purchasing.Deferred.Add(Vip);

            CreateReadyService();

            Assert.That(service.IsOwned(Premium), Is.True);
            Assert.That(service.GetProductState(Premium), Is.EqualTo(ProductState.Owned));
            Assert.That(service.GetProductState(Vip), Is.EqualTo(ProductState.Deferred));
        }

        // Why: refunds and expired subscriptions must remove access when purchases are refreshed.
        [Test]
        public void RefreshPurchases_RemovesProductsNoLongerOwned()
        {
            purchasing.Owned.Add(Premium);
            purchasing.Owned.Add(Vip);
            CreateReadyService();

            purchasing.Owned.Remove(Vip);
            service.RefreshPurchases();

            Assert.That(service.IsOwned(Premium), Is.True);
            Assert.That(service.IsOwned(Vip), Is.False);
            Assert.That(service.GetProductState(Vip), Is.EqualTo(ProductState.Available));
        }

        // Why: a network blip during a refresh must not take away things the player owns.
        [Test]
        public void RefreshPurchases_FailedFetch_KeepsExistingOwnership()
        {
            purchasing.Owned.Add(Premium);
            CreateReadyService();

            purchasing.OnFetch = _ =>
                Task.FromResult(new FetchPurchasesResult(FetchStatus.Failed, "network unreachable"));
            service.RefreshPurchases();

            Assert.That(service.IsOwned(Premium), Is.True);
        }

        // Why: ownership is still known while the store is disconnected, so owned content must stay unlocked.
        [Test]
        public void OwnedProducts_StayOwnedWhileStoreIsDisconnected()
        {
            purchasing.Owned.Add(Premium);
            CreateReadyService();

            store.RaiseDisconnected("connection lost");

            Assert.That(service.State, Is.EqualTo(IAPState.WaitingToRetry));
            Assert.That(service.GetProductState(Premium), Is.EqualTo(ProductState.Owned));
            Assert.That(service.GetProductState(Gems), Is.EqualTo(ProductState.Unavailable));
        }

        // Why: refresh is fire-and-forget (it runs on app resume). A throwing store must be logged,
        // not lost as an unobserved task exception or thrown back at the caller.
        [Test]
        public void RefreshPurchases_FetchThrows_LogsErrorWithoutThrowing()
        {
            CreateReadyService();
            purchasing.OnFetch = _ => throw new InvalidOperationException("billing client crashed");

            LogAssert.Expect(LogType.Error, new Regex("purchases refresh failed"));
            Assert.DoesNotThrow(() => service.RefreshPurchases());
        }

        // Why: a refresh before initialisation finishes would race the initial fetch.
        [Test]
        public void RefreshPurchases_BeforeReady_DoesNothing()
        {
            CreateService();

            service.RefreshPurchases();

            Assert.That(purchasing.FetchCalls, Is.Zero);
        }

        // ==================================================================================
        // 3. Initialisation and retry
        // ==================================================================================

        // Why: the main startup path. The UI binds to these state changes, and the backoff must reset after success.
        [Test]
        public void Initialise_Success_GoesInitialisingThenReady()
        {
            CreateService();

            service.Initialise();

            Assert.That(states, Is.EqualTo(new[] { IAPState.Initialising, IAPState.Ready }));
            Assert.That(timer.ResetCount, Is.EqualTo(1));
            Assert.That(timer.ScheduleCount, Is.Zero);
        }

        // Why: billing is often unavailable at first (no network, store app updating). The service must retry, not give up.
        [Test]
        public void Initialise_ConnectFails_WaitsToRetry()
        {
            store.OnConnect = _ => ConnectFailed();
            CreateService();

            service.Initialise();

            Assert.That(service.State, Is.EqualTo(IAPState.WaitingToRetry));
            Assert.That(timer.ScheduleCount, Is.EqualTo(1));
            Assert.That(productService.FetchCalls, Is.Zero);
        }

        // Why: without products, purchases can't be mapped to products, so the service must stop and retry.
        [Test]
        public void Initialise_ProductFetchFails_WaitsToRetryWithoutFetchingPurchases()
        {
            productService.OnFetch = _ =>
                Task.FromResult(new FetchProductsResult(FetchStatus.Failed, "timed out"));
            CreateService();

            service.Initialise();

            Assert.That(service.State, Is.EqualTo(IAPState.WaitingToRetry));
            Assert.That(purchasing.FetchCalls, Is.Zero);
            Assert.That(timer.ScheduleCount, Is.EqualTo(1));
        }

        // Why: going Ready without knowing what the player owns would show owned items as buyable.
        [Test]
        public void Initialise_PurchasesFetchFails_WaitsToRetry()
        {
            purchasing.OnFetch = _ =>
                Task.FromResult(new FetchPurchasesResult(FetchStatus.Failed, "timed out"));
            CreateService();

            service.Initialise();

            Assert.That(service.State, Is.EqualTo(IAPState.WaitingToRetry));
            Assert.That(timer.ScheduleCount, Is.EqualTo(1));
        }

        // Why: a store SDK that throws must not leave the service stuck in Initialising forever.
        [Test]
        public void Initialise_ConnectThrows_LogsErrorAndWaitsToRetry()
        {
            store.OnConnect = _ => throw new InvalidOperationException("billing SDK missing");
            CreateService();

            LogAssert.Expect(LogType.Error, new Regex("initialisation failed"));
            service.Initialise();

            Assert.That(service.State, Is.EqualTo(IAPState.WaitingToRetry));
            Assert.That(timer.ScheduleCount, Is.EqualTo(1));
        }

        // Why: IAPService relies on this order (products first, so orders can be mapped to products).
        [Test]
        public void Initialise_ConnectsThenFetchesProductsThenPurchases()
        {
            CreateService();

            service.Initialise();

            Assert.That(
                callLog,
                Is.EqualTo(
                    new[]
                    {
                        FakeStoreService.CallName,
                        FakeProductService.CallName,
                        FakePurchasingService.CallName,
                    }
                )
            );
        }

        // Why: proves that a retry actually recovers, and that StateChanged reports the whole sequence.
        [Test]
        public void RetryTimer_AfterFailure_RetriesUntilReady()
        {
            int attempts = 0;
            store.OnConnect = _ => ++attempts == 1 ? ConnectFailed() : Connected();
            CreateService();
            service.Initialise();

            timer.Fire();

            Assert.That(service.State, Is.EqualTo(IAPState.Ready));
            Assert.That(store.ConnectCalls, Is.EqualTo(2));
            Assert.That(
                states,
                Is.EqualTo(
                    new[]
                    {
                        IAPState.Initialising,
                        IAPState.WaitingToRetry,
                        IAPState.Initialising,
                        IAPState.Ready,
                    }
                )
            );
        }

        // Why: a late or duplicate timer callback must not restart a connection that's already working.
        [Test]
        public void RetryTimer_WhenNotWaitingToRetry_IsIgnored()
        {
            CreateReadyService();

            timer.Fire();

            Assert.That(store.ConnectCalls, Is.EqualTo(1));
            Assert.That(service.State, Is.EqualTo(IAPState.Ready));
        }

        // Why: Initialise may be called from more than one place, and that must not open parallel connections.
        [Test]
        public void Initialise_CalledTwice_ConnectsOnce()
        {
            var connect = new TaskCompletionSource<StoreConnectResult>();
            store.OnConnect = _ => connect.Task;
            CreateService();

            service.Initialise();
            service.Initialise();

            Assert.That(store.ConnectCalls, Is.EqualTo(1));
        }

        // Why: checks that the inspector timeouts reach the store calls. Custom values avoid passing by coincidence.
        [Test]
        public void Initialise_UsesTimeoutsFromSettings()
        {
            JsonUtility.FromJsonOverwrite(
                "{\"connectTimeoutSeconds\":7,\"fetchTimeoutSeconds\":9}",
                settings
            );
            CreateService();

            service.Initialise();

            Assert.That(store.LastConnectTimeout, Is.EqualTo(TimeSpan.FromSeconds(7)));
            Assert.That(productService.LastFetchTimeout, Is.EqualTo(TimeSpan.FromSeconds(9)));
            Assert.That(purchasing.LastFetchTimeout, Is.EqualTo(TimeSpan.FromSeconds(9)));
        }

        // ==================================================================================
        // 4. Disconnects and late results
        // ==================================================================================

        // Why: mobile billing connections drop. The service must notice and reconnect by itself.
        [Test]
        public void StoreDisconnected_WhileReady_WaitsToRetryThenReconnects()
        {
            CreateReadyService();

            store.RaiseDisconnected("service disconnected");

            Assert.That(service.State, Is.EqualTo(IAPState.WaitingToRetry));
            Assert.That(timer.ScheduleCount, Is.EqualTo(1));

            timer.Fire();

            Assert.That(service.State, Is.EqualTo(IAPState.Ready));
            Assert.That(store.ConnectCalls, Is.EqualTo(2));
        }

        // Why: a disconnect during initialisation is handled by the in-flight attempt. Scheduling a second retry
        // on top of it would run two initialisations at once.
        [Test]
        public void StoreDisconnected_WhileInitialising_IsIgnored()
        {
            var connect = new TaskCompletionSource<StoreConnectResult>();
            store.OnConnect = _ => connect.Task;
            CreateService();
            service.Initialise();

            store.RaiseDisconnected("blip");

            Assert.That(service.State, Is.EqualTo(IAPState.Initialising));
            Assert.That(timer.ScheduleCount, Is.Zero);

            connect.SetResult(new StoreConnectResult(ConnectStatus.Connected));

            Assert.That(service.State, Is.EqualTo(IAPState.Ready));
        }

        // Why: the host can be destroyed while initialisation is still in flight. Late results must not
        // keep fetching or schedule retries on a disposed service.
        [Test]
        public void Dispose_DuringInitialisation_IgnoresLateResult()
        {
            var connect = new TaskCompletionSource<StoreConnectResult>();
            store.OnConnect = _ => connect.Task;
            CreateService();
            service.Initialise();

            service.Dispose();
            connect.SetResult(new StoreConnectResult(ConnectStatus.Connected));

            Assert.That(productService.FetchCalls, Is.Zero);
            Assert.That(timer.ScheduleCount, Is.Zero);
            Assert.That(timer.ResetCount, Is.Zero);
        }

        // ==================================================================================
        // 5. Subscriber isolation: a bug in game UI code must not break purchasing
        // ==================================================================================

        // Why: one throwing UI handler must not stop other handlers, such as the one that saves the purchase.
        [Test]
        public void ThrowingPurchaseUpdatedSubscriber_DoesNotBlockOtherSubscribers()
        {
            CreateReadyService();
            var laterSubscriber = new List<PurchaseResult>();
            service.PurchaseUpdated += _ => throw new InvalidOperationException("UI bug");
            service.PurchaseUpdated += laterSubscriber.Add;

            LogAssert.Expect(LogType.Error, new Regex(SubscriberThrewPattern));
            StoreReports(PurchaseStatus.Success, Premium);

            Assert.That(laterSubscriber, Has.Count.EqualTo(1));
            Assert.That(service.IsOwned(Premium), Is.True);
        }

        // Why: ProductsChanged fires in the middle of initialisation, so a throwing handler must not abort it.
        [Test]
        public void ThrowingProductsChangedSubscriber_DoesNotBreakInitialisation()
        {
            CreateService();
            bool thrown = false;
            int laterSubscriberCalls = 0;
            service.ProductsChanged += () =>
            {
                if (!thrown)
                {
                    thrown = true;
                    throw new InvalidOperationException("UI bug");
                }
            };
            service.ProductsChanged += () => laterSubscriberCalls++;

            LogAssert.Expect(LogType.Error, new Regex(SubscriberThrewPattern));
            service.Initialise();

            Assert.That(service.State, Is.EqualTo(IAPState.Ready));
            Assert.That(laterSubscriberCalls, Is.GreaterThan(0));
        }

        // Why: the same as above, for StateChanged.
        [Test]
        public void ThrowingStateChangedSubscriber_DoesNotBreakInitialisation()
        {
            CreateService();
            bool thrown = false;
            var laterSubscriber = new List<IAPState>();
            service.StateChanged += _ =>
            {
                if (!thrown)
                {
                    thrown = true;
                    throw new InvalidOperationException("UI bug");
                }
            };
            service.StateChanged += laterSubscriber.Add;

            LogAssert.Expect(LogType.Error, new Regex(SubscriberThrewPattern));
            service.Initialise();

            Assert.That(service.State, Is.EqualTo(IAPState.Ready));
            Assert.That(laterSubscriber, Is.EqualTo(new[] { IAPState.Initialising, IAPState.Ready }));
        }

        // ==================================================================================
        // 6. Product state details
        // ==================================================================================

        // Why: shop UI binds to GetProductState for every button, so each basic case must give the right answer.
        [Test]
        public void GetProductState_ReflectsReadinessAndStoreAvailability()
        {
            CreateService();
            Assert.That(service.GetProductState(Gems), Is.EqualTo(ProductState.Unavailable), "before Ready");

            service.Initialise();

            Assert.That(service.GetProductState(Gems), Is.EqualTo(ProductState.Available));
            Assert.That(service.GetProductState(Retired), Is.EqualTo(ProductState.Unavailable));
            Assert.That(service.GetProductState(NotInStore), Is.EqualTo(ProductState.Unavailable));
            Assert.That(service.GetProductState(null), Is.EqualTo(ProductState.Unavailable));
            Assert.That(service.GetProductState(string.Empty), Is.EqualTo(ProductState.Unavailable));
            Assert.That(service.IsOwned(null), Is.False);
        }

        // Why: if an owned product's order is redelivered, the UI should still show Owned, not a spinner.
        [Test]
        public void GetProductState_OwnedTakesPriorityOverProcessing()
        {
            purchasing.Owned.Add(Premium);
            CreateReadyService();

            StoreReports(PurchaseStatus.Processing, Premium);

            Assert.That(service.GetProductState(Premium), Is.EqualTo(ProductState.Owned));
        }

        // ==================================================================================
        // 7. Lifetime: dispose and construction
        // ==================================================================================

        // Why: store services can outlive the IAPService. Leftover subscriptions would leak it and run handlers on a dead object.
        [Test]
        public void Dispose_UnsubscribesFromUnderlyingServices()
        {
            CreateReadyService();
            Assert.That(store.DisconnectedSubscriberCount, Is.EqualTo(1), "precondition");

            service.Dispose();

            Assert.That(store.DisconnectedSubscriberCount, Is.Zero);
            Assert.That(productService.ProductsFetchedSubscriberCount, Is.Zero);
            Assert.That(purchasing.PurchasesFetchedSubscriberCount, Is.Zero);
            Assert.That(purchasing.PurchaseUpdatedSubscriberCount, Is.Zero);
        }

        // Why: a pending retry must not reconnect to the store after the service is gone.
        [Test]
        public void Dispose_CancelsPendingRetry()
        {
            store.OnConnect = _ => ConnectFailed();
            CreateService();
            service.Initialise();
            Assert.That(timer.IsScheduled, Is.True, "precondition");

            service.Dispose();
            timer.Fire(); // A callback already queued when Dispose ran must be ignored as well.

            Assert.That(timer.CancelCount, Is.EqualTo(1));
            Assert.That(store.ConnectCalls, Is.EqualTo(1));
        }

        // Why: the store connection (for example a Play Billing client) must be released when the service is disposed.
        [Test]
        public void Dispose_DisposesUnderlyingServices()
        {
            CreateReadyService();

            service.Dispose();

            Assert.That(store.DisposeCount, Is.EqualTo(1));
            Assert.That(productService.DisposeCount, Is.EqualTo(1));
            Assert.That(purchasing.DisposeCount, Is.EqualTo(1));
        }

        // Why: using a disposed service is a bug in the caller and should fail loudly.
        [Test]
        public void PublicMethods_AfterDispose_ThrowObjectDisposed()
        {
            CreateReadyService();
            service.Dispose();

            Assert.Throws<ObjectDisposedException>(() => service.Initialise());
            Assert.Throws<ObjectDisposedException>(() => service.Purchase(Gems));
            Assert.Throws<ObjectDisposedException>(() => service.RefreshPurchases());
        }

        // Why: Dispose can run from several teardown paths, and a second call must be harmless.
        [Test]
        public void Dispose_Twice_IsSafe()
        {
            CreateReadyService();

            service.Dispose();
            Assert.DoesNotThrow(() => service.Dispose());
            Assert.That(store.DisposeCount, Is.EqualTo(1));
        }

        // Why: a missing dependency should fail when the service is built, not later in a store callback.
        [Test]
        public void Constructor_NullDependency_ThrowsArgumentNull()
        {
            Func<Action, IBackOffTimer> timerFactory = onElapsed => new FakeBackOffTimer(onElapsed);

            Assert.That(
                Assert.Throws<ArgumentNullException>(() =>
                    new IAPService(null, productService, purchasing, settings, timerFactory)
                ).ParamName,
                Is.EqualTo("storeService")
            );
            Assert.That(
                Assert.Throws<ArgumentNullException>(() =>
                    new IAPService(store, null, purchasing, settings, timerFactory)
                ).ParamName,
                Is.EqualTo("productService")
            );
            Assert.That(
                Assert.Throws<ArgumentNullException>(() =>
                    new IAPService(store, productService, null, settings, timerFactory)
                ).ParamName,
                Is.EqualTo("purchasingService")
            );
            Assert.That(
                Assert.Throws<ArgumentNullException>(() =>
                    new IAPService(store, productService, purchasing, null, timerFactory)
                ).ParamName,
                Is.EqualTo("settings")
            );
        }

        // ==================================================================================
        // Helpers
        // ==================================================================================

        private void CreateService()
        {
            SynchronizationContext.SetSynchronizationContext(null);
            service = new IAPService(
                store,
                productService,
                purchasing,
                settings,
                onElapsed => timer = new FakeBackOffTimer(onElapsed)
            );
            service.StateChanged += states.Add;
            service.PurchaseUpdated += purchaseResults.Add;
            service.ProductsChanged += () => productsChangedCount++;
        }

        private void CreateReadyService()
        {
            CreateService();
            service.Initialise();
            Assert.That(
                service.State,
                Is.EqualTo(IAPState.Ready),
                "Precondition: the service should reach Ready synchronously when the fakes complete immediately."
            );
        }

        private void StoreReports(
            PurchaseStatus status,
            string productId,
            PurchaseFailureKind failureKind = PurchaseFailureKind.None
        )
        {
            purchasing.RaisePurchaseUpdated(
                PurchaseResult.FromSingleId(status, productId, "txn-1", failureKind: failureKind)
            );
        }

        private static ProductInfo Product(
            string id,
            IAPProductType kind,
            bool availableToPurchase = true
        )
        {
            return new ProductInfo(
                id,
                kind,
                id + " title",
                id + " description",
                "$0.99",
                0.99m,
                "USD",
                availableToPurchase
            );
        }

        private static Task<StoreConnectResult> Connected() =>
            Task.FromResult(new StoreConnectResult(ConnectStatus.Connected));

        private static Task<StoreConnectResult> ConnectFailed() =>
            Task.FromResult(new StoreConnectResult(ConnectStatus.Failed, "billing unavailable"));
    }
}
