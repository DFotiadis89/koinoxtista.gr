record AccountLogin(Guid Id, string Hash);
interface IIdentityStore
{
    Task<bool> Register(string login, string hash);
    Task<AccountLogin?> Find(string login);
}

interface ICommunityStore
{
    Task Initialize();
    Task<bool> Ready();
    Task<List<object>> List(Guid person);
    Task<T> Apply<T>(Guid id, Guid actor, Func<Community,T> operation,
        bool write = false, bool join = false, Community? create = null);
}
