var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var books = new List<Book>
{
    new(1, "C# in Depth", "Jon Skeet", 2019, "Programming"),
    new(2, "Designing Data-Intensive Applications", "Martin Kleppmann", 2017, "Architecture"),
    new(3, "Clean Code", "Robert C. Martin", 2008, "Software Engineering"),
    new(4, "The Pragmatic Programmer", "Andrew Hunt and David Thomas", 1999, "Programming"),
    new(5, "Refactoring", "Martin Fowler", 2018, "Software Engineering")
};

app.MapGet("/", () => "Hello World!");

app.Run();

record Book(
    int Id,
    string Title,
    string Author,
    int Year,
    string Genre
);
