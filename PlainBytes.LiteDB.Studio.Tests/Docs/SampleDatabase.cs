using System.Text;
using PlainBytes.LiteDB.Studio.Tests.Services;

namespace PlainBytes.LiteDB.Studio.Tests.Docs;

/// <summary>
/// The shop database the docs screenshots show: fictional customers, their orders and two files,
/// built from fixed data, so every run draws the same pictures.
/// </summary>
internal static class SampleDatabase
{
    /// <summary>The file name the sidebar and the tabs show.</summary>
    public const string FileName = "shop.db";

    /// <summary>The CSV file the import dialog previews.</summary>
    public const string CsvFileName = "suppliers.csv";

    /// <summary>The text file in the file storage, which the preview shows.</summary>
    public const string TextFileId = "welcome.txt";

    private static readonly (string Name, string Email, string City, string Country, string Tier)[] Customers =
    [
        ("Ada Lindqvist", "ada.lindqvist@example.com", "Uppsala", "Sweden", "gold"),
        ("Bruno Ferreira", "bruno.ferreira@example.com", "Porto", "Portugal", "silver"),
        ("Chloé Martin", "chloe.martin@example.com", "Lyon", "France", "bronze"),
        ("Dmitri Volkov", "dmitri.volkov@example.com", "Leipzig", "Germany", "silver"),
        ("Elena Rossi", "elena.rossi@example.com", "Torino", "Italy", "gold"),
        ("Farid Haddad", "farid.haddad@example.com", "Amsterdam", "Netherlands", "bronze"),
        ("Greta Novak", "greta.novak@example.com", "Zagreb", "Croatia", "silver"),
        ("Hiro Tanaka", "hiro.tanaka@example.com", "Aarhus", "Denmark", "bronze"),
        ("Ines García", "ines.garcia@example.com", "Valencia", "Spain", "gold"),
        ("Jonas Weber", "jonas.weber@example.com", "Basel", "Switzerland", "silver"),
        ("Katarzyna Zielińska", "kasia.zielinska@example.com", "Gdańsk", "Poland", "bronze"),
        ("Liam O'Connor", "liam.oconnor@example.com", "Dublin", "Ireland", "gold"),
        ("Maja Horvat", "maja.horvat@example.com", "Ljubljana", "Slovenia", "bronze"),
        ("Nils Berg", "nils.berg@example.com", "Bergen", "Norway", "silver"),
        ("Olivia Brown", "olivia.brown@example.com", "Bristol", "United Kingdom", "silver"),
        ("Pavel Dvořák", "pavel.dvorak@example.com", "Praha", "Czechia", "bronze"),
        ("Quentin Dubois", "quentin.dubois@example.com", "Bruxelles", "Belgium", "gold"),
        ("Rosa Schmidt", "rosa.schmidt@example.com", "Wien", "Austria", "silver"),
        ("Sofia Papadopoulou", "sofia.papadopoulou@example.com", "Athína", "Greece", "bronze"),
        ("Tomás Kovács", "tomas.kovacs@example.com", "Budapest", "Hungary", "gold"),
    ];

    private static readonly (string Sku, string Name, decimal Price)[] Products =
    [
        ("MUG-01", "Enamel mug", 14.50m),
        ("NB-A5", "A5 notebook", 9.90m),
        ("PEN-BK", "Fountain pen", 32.00m),
        ("TOTE-N", "Canvas tote", 18.00m),
        ("LAMP-D", "Desk lamp", 64.00m),
        ("TEA-GR", "Green tea, 100 g", 7.25m),
    ];

    private static readonly string[] Statuses = ["delivered", "delivered", "shipped", "delivered", "processing", "cancelled"];

    /// <summary>Creates <see cref="FileName"/> in the folder and returns its path.</summary>
    public static string Create(TempFolder folder)
    {
        var filename = folder.File(FileName);
        using var database = new LiteDatabase(new ConnectionString { Filename = filename, Collation = new Collation("en-US/IgnoreCase") });

        var customers = database.GetCollection("customers");
        customers.InsertBulk(Customers.Select((customer, i) => new BsonDocument
        {
            ["_id"] = i + 1,
            ["name"] = customer.Name,
            ["email"] = customer.Email,
            ["city"] = customer.City,
            ["country"] = customer.Country,
            ["tier"] = customer.Tier,
            ["active"] = i % 7 != 6,
        }));
        customers.EnsureIndex("name", "$.name");

        var orders = database.GetCollection("orders");
        orders.InsertBulk(Enumerable.Range(0, 36).Select(Order));
        orders.EnsureIndex("customer", "$.customer");

        AddFile(database, TextFileId, "welcome.txt", Encoding.UTF8.GetBytes(WelcomeText), new DateTime(2024, 3, 4, 9, 30, 0, DateTimeKind.Utc));
        AddFile(database, "sales-2024-q1.csv", "sales-2024-q1.csv", Encoding.UTF8.GetBytes(ReportCsv), new DateTime(2024, 4, 2, 16, 5, 0, DateTimeKind.Utc));

        return filename;
    }

    /// <summary>Writes <see cref="CsvFileName"/> to the folder for the import dialog and returns its path.</summary>
    public static string CreateCsv(TempFolder folder)
    {
        var filename = folder.File(CsvFileName);
        File.WriteAllText(filename, SuppliersCsv, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return filename;
    }

    private static BsonDocument Order(int i)
    {
        var lines = new BsonArray();
        for (var line = 0; line < 1 + i % 3; line++)
        {
            var product = Products[(i + line * 2) % Products.Length];
            lines.Add(new BsonDocument
            {
                ["sku"] = product.Sku,
                ["name"] = product.Name,
                ["quantity"] = 1 + (i + line) % 4,
                ["price"] = product.Price,
            });
        }

        var total = lines.Sum(line => line["price"].AsDecimal * line["quantity"].AsInt32);
        return new BsonDocument
        {
            ["_id"] = 1001 + i,
            ["customer"] = 1 + i * 7 % Customers.Length,
            ["date"] = new DateTime(2024, 1 + i % 12, 1 + i * 11 % 28, 0, 0, 0, DateTimeKind.Utc),
            ["status"] = Statuses[i % Statuses.Length],
            ["lines"] = lines,
            ["total"] = total,
        };
    }

    /// <summary>Uploads the file, then sets its upload date to a fixed one, as the engine stamps the current time.</summary>
    private static void AddFile(LiteDatabase database, string id, string name, byte[] content, DateTime uploaded)
    {
        using (var stream = new MemoryStream(content))
        {
            database.FileStorage.Upload(id, name, stream);
        }

        var files = database.GetCollection("_files");
        var info = files.FindById(id);
        info["uploadDate"] = uploaded;
        files.Update(info);
    }

    private const string WelcomeText =
        """
        Welcome to the shop database

        This database holds the customers, their orders and a few files.

        - customers: one document per customer
        - orders: one document per order, with its lines and the total
        - _files and _chunks: the file storage, such as this note
        """;

    private const string ReportCsv =
        """
        month,orders,revenue
        2024-01,3,212.40
        2024-02,3,187.15
        2024-03,3,240.90
        """;

    private const string SuppliersCsv =
        """
        _id,name,country,contact,since
        1,Nordic Paper Co.,Sweden,orders@nordicpaper.example,2018-05-02
        2,Atelier Céramique,France,hello@atelier-ceramique.example,2020-09-14
        3,Lisboa Textiles,Portugal,sales@lisboatextiles.example,2019-02-21
        4,Teehaus Brandt,Germany,info@teehaus-brandt.example,2021-11-08
        5,Lampworks Milano,Italy,trade@lampworks.example,2017-06-30
        6,Penhouse Praha,Czechia,b2b@penhouse.example,2022-03-17
        """;
}
