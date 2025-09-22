using Shared;
using Shared.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;

namespace Indexer
{
    public class DatabaseSqlite : IDatabase
    {
        private SqliteConnection _connection;

        public DatabaseSqlite()
        {
            var connectionStringBuilder = new SqliteConnectionStringBuilder();
            connectionStringBuilder.Mode = SqliteOpenMode.ReadWriteCreate;
            connectionStringBuilder.DataSource = Paths.SQLITE_DATABASE;

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Paths.SQLITE_DATABASE)!);

            _connection = new SqliteConnection(connectionStringBuilder.ConnectionString);
            _connection.Open();

            Execute("DROP TABLE IF EXISTS Occ");
            Execute("DROP TABLE IF EXISTS document");
            Execute("CREATE TABLE document(id INTEGER PRIMARY KEY, url TEXT, idxTime TEXT, creationTime TEXT)");
            Execute("DROP TABLE IF EXISTS word");
            Execute("CREATE TABLE word(id INTEGER PRIMARY KEY, name VARCHAR(50))");
            Execute("CREATE TABLE Occ(wordId INTEGER, docId INTEGER, "
                    + "FOREIGN KEY (wordId) REFERENCES word(id), "
                    + "FOREIGN KEY (docId) REFERENCES document(id))");
            Execute("CREATE INDEX word_index ON Occ (wordId)");
        }

        private void Execute(string sql)
        {
            var cmd = _connection.CreateCommand();
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }

        public void InsertAllWords(Dictionary<string, int> res)
        {
            using (var transaction = _connection.BeginTransaction())
            {
                var command = _connection.CreateCommand();
                command.CommandText = @"INSERT INTO word(id, name) VALUES(@id,@name)";

                var paramName = command.CreateParameter();
                paramName.ParameterName = "@name";
                command.Parameters.Add(paramName);

                var paramId = command.CreateParameter();
                paramId.ParameterName = "@id";
                command.Parameters.Add(paramId);

                foreach (var p in res)
                {
                    paramName.Value = p.Key;
                    paramId.Value = p.Value;
                    command.ExecuteNonQuery();
                }

                transaction.Commit();
            }
        }

        public void InsertAllOcc(int docId, ISet<int> wordIds)
        {
            using (var transaction = _connection.BeginTransaction())
            {
                var command = _connection.CreateCommand();
                command.CommandText = @"INSERT INTO occ(wordId, docId) VALUES(@wordId,@docId)";

                var paramwordId = command.CreateParameter();
                paramwordId.ParameterName = "@wordId";
                command.Parameters.Add(paramwordId);

                var paramDocId = command.CreateParameter();
                paramDocId.ParameterName = "@docId";
                paramDocId.Value = docId;
                command.Parameters.Add(paramDocId);

                foreach (var p in wordIds)
                {
                    paramwordId.Value = p;
                    command.ExecuteNonQuery();
                }

                transaction.Commit();
            }
        }

        public void InsertWord(int id, string value)
        {
            var insertCmd = new SqliteCommand("INSERT INTO word(id, name) VALUES(@id,@name)", _connection);

            insertCmd.Parameters.Add(new SqliteParameter("@name", value));
            insertCmd.Parameters.Add(new SqliteParameter("@id", id));

            insertCmd.ExecuteNonQuery();
        }

        public void InsertDocument(BEDocument doc)
        {
            var insertCmd = new SqliteCommand(
                "INSERT INTO document(id, url, idxTime, creationTime) VALUES(@id,@url,@idxTime,@creationTime)",
                _connection);

            insertCmd.Parameters.Add(new SqliteParameter("@id", doc.mId));
            insertCmd.Parameters.Add(new SqliteParameter("@url", doc.mUrl));
            insertCmd.Parameters.Add(new SqliteParameter("@idxTime", doc.mIdxTime));
            insertCmd.Parameters.Add(new SqliteParameter("@creationTime", doc.mCreationTime));

            insertCmd.ExecuteNonQuery();
        }

        public Dictionary<string, int> GetAllWords()
        {
            var res = new Dictionary<string, int>();
            var selectCmd = _connection.CreateCommand();
            selectCmd.CommandText = "SELECT * FROM word";

            using (var reader = selectCmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    var id = reader.GetInt32(0);
                    var w = reader.GetString(1);
                    res.Add(w, id);
                }
            }

            return res;
        }

        public int DocumentCounts
        {
            get
            {
                var selectCmd = _connection.CreateCommand();
                selectCmd.CommandText = "SELECT count(*) FROM document";

                using (var reader = selectCmd.ExecuteReader())
                {
                    if (reader.Read())
                        return reader.GetInt32(0);
                }

                return -1;
            }
        }

        // ---------- IDatabase implementation ----------

        public List<int> GetWordIds(string[] query, out List<string> outIgnored)
        {
            outIgnored = new List<string>();
            var ids = new List<int>();
            if (query == null || query.Length == 0) return ids;

            var names = query.Select((w, i) => new { w, p = $"@w{i}" }).ToList();
            var cmd = _connection.CreateCommand();
            cmd.CommandText = $"SELECT id, name FROM word WHERE name IN ({string.Join(",", names.Select(n => n.p))})";
            foreach (var n in names)
                cmd.Parameters.Add(new SqliteParameter(n.p, n.w));

            var found = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    found[r.GetString(1)] = r.GetInt32(0);

            foreach (var w in query)
            {
                if (found.TryGetValue(w, out var id)) ids.Add(id);
                else outIgnored.Add(w);
            }

            return ids;
        }

        public BEDocument GetDocDetails(int docId)
        {
            var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT id, url, idxTime, creationTime FROM document WHERE id = @id";
            cmd.Parameters.Add(new SqliteParameter("@id", docId));

            using (var r = cmd.ExecuteReader())
            {
                if (r.Read())
                {
                    return new BEDocument
                    {
                        mId = r.GetInt32(0),
                        mUrl = r.GetString(1),
                        mIdxTime = r.GetString(2),
                        mCreationTime = r.GetString(3)
                    };
                }
            }

            return new BEDocument { mId = docId, mUrl = "", mIdxTime = "", mCreationTime = "" };
        }

        public List<KeyValuePair<int, int>> GetDocuments(List<int> wordIds)
        {
            var result = new List<KeyValuePair<int, int>>();
            if (wordIds == null || wordIds.Count == 0) return result;

            var ps = wordIds.Select((id, i) => new { id, p = $"@p{i}" }).ToList();
            var cmd = _connection.CreateCommand();
            cmd.CommandText = $@"
                SELECT docId, COUNT(*) AS hits
                FROM Occ
                WHERE wordId IN ({string.Join(",", ps.Select(x => x.p))})
                GROUP BY docId
                ORDER BY hits DESC, docId ASC";
            foreach (var x in ps)
                cmd.Parameters.Add(new SqliteParameter(x.p, x.id));

            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    result.Add(new KeyValuePair<int, int>(r.GetInt32(0), r.GetInt32(1)));

            return result;
        }

        public List<int> getMissing(int docId, List<int> wordIds)
        {
            var missing = new HashSet<int>(wordIds ?? Enumerable.Empty<int>());
            if (missing.Count == 0) return missing.ToList();

            var ps = missing.Select((id, i) => new { id, p = $"@p{i}" }).ToList();
            var cmd = _connection.CreateCommand();
            cmd.CommandText = $@"
                SELECT DISTINCT wordId
                FROM Occ
                WHERE docId = @docId AND wordId IN ({string.Join(",", ps.Select(x => x.p))})";
            cmd.Parameters.Add(new SqliteParameter("@docId", docId));
            foreach (var x in ps)
                cmd.Parameters.Add(new SqliteParameter(x.p, x.id));

            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    missing.Remove(r.GetInt32(0));

            return missing.ToList();
        }

        public List<string> WordsFromIds(List<int> wordIds)
        {
            var res = new List<string>();
            if (wordIds == null || wordIds.Count == 0) return res;

            var ps = wordIds.Select((id, i) => new { id, p = $"@p{i}" }).ToList();
            var cmd = _connection.CreateCommand();
            cmd.CommandText = $"SELECT name FROM word WHERE id IN ({string.Join(",", ps.Select(x => x.p))})";
            foreach (var x in ps)
                cmd.Parameters.Add(new SqliteParameter(x.p, x.id));

            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    res.Add(r.GetString(0));

            return res;
        }
    }
}
