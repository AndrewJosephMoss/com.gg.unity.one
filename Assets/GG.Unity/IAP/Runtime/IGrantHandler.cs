using System.Collections.Generic;
using System.Threading.Tasks;

namespace GG.Unity.IAP
{
    public interface IGrantHandler
    {
        Task<GrantResult> GrantProductsAsync(GrantRequest grantRequest);
    }

    public struct GrantRequest
    {
        public IEnumerable<string> ProductIds { get; }
        public string TransactionId { get;}
        public string Receipt { get; }

        public GrantRequest(
            IEnumerable<string> productIds,
            string transactionId,
            string receipt
        )
        {
            ProductIds = productIds;
            TransactionId = transactionId;
            Receipt = receipt;
        }
    }

    public class GrantResult
    {
        public string ProductId { get; private set; }
        public GrantStatus Status { get; private set; }
        public string Error { get; private set; }

        private GrantResult(string productId, GrantStatus status, string error = null)
        {
            ProductId = productId;
            Status = status;
            Error = error;
        }

        public static GrantResult From(string productId, GrantStatus status, string error = null)
        {
            return new GrantResult(productId, status, error);
        }
    }

    public enum GrantStatus
    {
        Success,
        Failed,
    }
}
