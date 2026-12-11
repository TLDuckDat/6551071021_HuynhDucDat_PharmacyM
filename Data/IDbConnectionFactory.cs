using System.Data.Common;
using System.Threading.Tasks;

namespace PharmacyManagement.Data
{
    public interface IDbConnectionFactory
    {
        Task<DbConnection> CreateConnectionAsync();

    }
}
