// ***Claude created tests***
using NUnit.Framework;

namespace GG.Unity.IAP.Tests
{
    /// <summary>
    /// Edit Mode tests for the data types in IGrantHandler.cs. These only check that values are carried
    /// through unchanged, so they're low value. Ordered most important first.
    /// </summary>
    public sealed class IGrantHandlerTests
    {
        // Why: the purchasing service decides whether to confirm an order based on this result,
        // so status and product id must come through exactly as the grant handler set them.
        [Test]
        public void GrantResult_From_StoresValues()
        {
            GrantResult failed = GrantResult.From("gems", GrantStatus.Failed, "inventory server down");
            GrantResult succeeded = GrantResult.From("premium", GrantStatus.Success);

            Assert.That(failed.ProductId, Is.EqualTo("gems"));
            Assert.That(failed.Status, Is.EqualTo(GrantStatus.Failed));
            Assert.That(failed.Error, Is.EqualTo("inventory server down"));

            Assert.That(succeeded.ProductId, Is.EqualTo("premium"));
            Assert.That(succeeded.Status, Is.EqualTo(GrantStatus.Success));
            Assert.That(succeeded.Error, Is.Null);
        }

        // Why: grant handlers use the transaction id and receipt for server-side validation and to avoid
        // granting the same order twice.
        [Test]
        public void GrantRequest_StoresValues()
        {
            var ids = new[] { "gems", "premium" };

            var request = new GrantRequest(ids, "txn-1", "receipt-data");

            Assert.That(request.ProductIds, Is.EqualTo(ids));
            Assert.That(request.TransactionId, Is.EqualTo("txn-1"));
            Assert.That(request.Receipt, Is.EqualTo("receipt-data"));
        }
    }
}
