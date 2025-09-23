using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;
using Shared;
using Shared.Model;

namespace Search.Api
{
    /// <summary>
    /// Read-only adapter til SQLite, der implementerer IDatabase
    /// og kun læser fra en eksisterende database oprettet af indexer.
    /// </summary>
    public class DatabaseSqliteReader : IDatabase
    {
        private readonly SqliteConnection _connection;

        public DatabaseSqliteReader()
        {
            var csb = new SqliteConnectionStringBuilder
            {
                DataSource = Paths.SQLITE_DATABASE,
                Mode = SqliteOpenMode.ReadOnly
            };

            _connection = new SqliteConnection(csb.ToString());
            _connection.Open();
        }

        // ------------------------------------------------------------
        // IDatabase implementation (ALLE METODER)
        // ------------------------------------------------------------

        public List<int> GetWordIds(string[] query, out List<string> outIgnored)
        {
            var result = new List<int>();
            outIgnored = new List<string>();
            if (query == null || query.Length == 0) return result;

            foreach (var word in query)
            {
                var cmd = _connection.CreateCommand();
                cmd.CommandText = "SELECT id FROM word WHERE name = @name";
                cmd.Parameters.AddWithValue("@name", word);

                var obj = cmd.ExecuteScalar();
                if (obj is long l)
                    result.Add((int)l);
                else
                    outIgnored.Add(word);
            }

            return result;
        }

        public BEDocument GetDocDetails(int docId)
        {
            var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT id, url, idxTime, creationTime FROM document WHERE id = @id";
            cmd.Parameters.AddWithValue("@id", docId);

            using var r = cmd.ExecuteReader();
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

            // Returnér et tomt objekt i stedet for null (undgår nullable-advarsler)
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
            foreach (var x in ps) cmd.Parameters.AddWithValue(x.p, x.id);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var docId = r.GetInt32(0);
                var hits  = r.GetInt32(1);
                result.Add(new KeyValuePair<int, int>(docId, hits));
            }

            return result;
        }

        public List<int> getMissing(int docId, List<int> wordIds)
        {
            if (wordIds == null || wordIds.Count == 0) return new List<int>();

            var remaining = new HashSet<int>(wordIds);

            var ps = wordIds.Select((id, i) => new { id, p = $"@p{i}" }).ToList();
            var cmd = _connection.CreateCommand();
            cmd.CommandText = $@"
                SELECT DISTINCT wordId
                FROM Occ
                WHERE docId = @docId AND wordId IN ({string.Join(",", ps.Select(x => x.p))})";
            cmd.Parameters.AddWithValue("@docId", docId);
            foreach (var x in ps) cmd.Parameters.AddWithValue(x.p, x.id);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var present = r.GetInt32(0);
                remaining.Remove(present);
            }

            return remaining.ToList();
        }

        public List<string> WordsFromIds(List<int> wordIds)
        {
            var words = new List<string>();
            if (wordIds == null || wordIds.Count == 0) return words;

            var ps = wordIds.Select((id, i) => new { id, p = $"@p{i}" }).ToList();
            var cmd = _connection.CreateCommand();
            cmd.CommandText = $"SELECT name FROM word WHERE id IN ({string.Join(",", ps.Select(x => x.p))})";
            foreach (var x in ps) cmd.Parameters.AddWithValue(x.p, x.id);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                words.Add(r.GetString(0));
            }

            return words;
        }
    }
}
