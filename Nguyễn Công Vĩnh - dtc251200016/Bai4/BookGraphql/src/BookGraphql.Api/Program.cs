var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var books = new List<Book>
{
    new(1, "C# in Depth", "Jon Skeet", 2019, "Programming"),
    new(2, "Designing Data-Intensive Applications", "Martin Kleppmann", 2017, "Architecture"),
    new(3, "Clean Code", "Robert C. Martin", 2008, "Programming"),
    new(4, "Eloquent JavaScript", "Marijn Haverbeke", 2018, "Web"),
    new(5, "Learning Web Design", "Jennifer Robbins", 2018, "Web")
};

app.MapGet("/", () => "Hello World!");

app.Run();

record Book(int Id, string Title, string Author, int Year, string Genre);