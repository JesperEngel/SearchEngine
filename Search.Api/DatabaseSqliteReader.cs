using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using Shared;
using Shared.Model;

namespace Search.Api
{
    public class DatabaseSqliteReader : IDatabase
    {
        private readonly SqliteConnection _connection;

        public DatabaseSqliteReader()
        {
            var connectionStringBuilder = new SqliteConnectionStringBuilder
            {
                DataSource = Paths.SQLITE_DATABASE,
                Mode = SqliteOpenMode.ReadOnly
            };

            _connection = new SqliteConnection(connectionStringBuilder.ConnectionString);
            _connection.Open();
        }

        public List<int> GetWordIds(string[] query, out List<string> outIgnored)
        {
            var wordIds = new List<int>();
            outIgnored = new List<string>();

            foreach (var word in query)
            {
                var cmd = _connection.CreateCommand();
                cmd.CommandText = "SELECT id FROM word WHERE name = @name";
                cmd.Parameters.AddWithValue("@name", word);

                var result = cmd.ExecuteScalar();
                if (result != null)
                {
                    wordIds.Add(Convert.ToInt32(result));
                }
                else
                {
                    outIgnored.Add(word);
                }
            }

            return wordIds;
        }

        public BEDocument GetDocDetails(int docId)
        {
            var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT id, url, idxTime, creationTime FROM document WHERE id = @id";
            cmd.Parameters.AddWithValue("@id", docId);

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return new BEDocument
                {
                    mId = reader.GetInt32(0),
                    mUrl = reader.GetString(1),
                    mIdxTime = reader.GetString(2),
                    mCreationTime = reader.GetString(3)
                };
            }

            return null;
        }

        public List<KeyValuePair<int, int>> GetDocuments(List<int> wordIds)
        {
            var result = new List<KeyValuePair<int, int>>();

            foreach (var wid in wordIds)
            {
                var cmd = _connection.CreateCommand();
                cmd.CommandText = "SELECT docId FROM Occ WHERE wordId = @wid";
                cmd.Parameters.AddWithValue("@wid", wid);

                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    result.Add(new KeyValuePair<int, int>(reader.GetInt32(0), 1));
                }
            }

            return result;
        }

        public List<int> getMissing(int docId, List<int> wordIds)
        {
            var missing = new List<int>();

            foreach (var wid in wordIds)
            {
                var cmd = _connection.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM Occ WHERE docId = @docId AND wordId = @wid";
                cmd.Parameters.AddWithValue("@docId", docId);
                cmd.Parameters.AddWithValue("@wid", wid);

                var count = Convert.ToInt32(cmd.ExecuteScalar());
                if (count == 0)
                {
                    missing.Add(wid);
                }
            }

            return missing;
        }

        public List<string> WordsFromIds(List<int> wordIds)
        {
            var words = new List<string>();

            foreach (var wid in wordIds)
            {
                var cmd = _connection.CreateCommand();
                cmd.CommandText = "SELECT name FROM word WHERE id = @id";
                cmd.Parameters.AddWithValue("@id", wid);

                var result = cmd.ExecuteScalar();
                if (result != null)
                {
                    words.Add(result.ToString());
                }
            }

            return words;
        }
    }
}
