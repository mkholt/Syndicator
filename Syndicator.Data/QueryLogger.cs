namespace Syndicator.Data
{
    public class QueryLogger : IAsyncDisposable
    {
        private readonly StreamWriter _stream;

        public QueryLogger()
        {
            var path = DateTime.UtcNow.ToString("yyyy-MM-dd") + " - queries.txt";
            _stream = new(path, true);
        }

        public void LogQuery(string query)
        {
            _stream.WriteLine(query);
        }

        public void Dispose()
        {
            _stream.Dispose();
        }

        public async ValueTask DisposeAsync()
        {
            await _stream.DisposeAsync();
        }
    }
}
