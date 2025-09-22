using System;

namespace Shared
{
    public class Paths
    {
        // SQLite databasefil gemmes i en "data"-mappe under dit projekt
        public static readonly string SQLITE_DATABASE =  @"C:\Users\jespe\SearchEngine\data\seData\medium\search.db";
        // Postgres kan du ændre senere, hvis du skal bruge det
        public static readonly string POSTGRES_DATABASE = "Server=127.0.0.1:5432;User Id=oleeriksen;Password=1234;database=search";
    }
}
