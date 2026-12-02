using System.Text.Json;

namespace Submission.GraphqlApi;

internal sealed record GraphqlRequest(string? Query);
internal sealed record Submission(string StudentCode, string Status);
internal sealed record Assignment(int Id, string Title, string Description, DateOnly DueDate,
    bool IsOpen, List<Submission> Submissions);
internal sealed record GraphqlResponse(object? Data,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    List<GraphqlError>? Errors = null);
internal sealed record GraphqlError(string Message);

internal sealed class SimpleGraphqlExecutor(List<Assignment> assignments)
{
    private static readonly HashSet<string> AssignmentFields = new(StringComparer.Ordinal)
    {
        "id", "title", "description", "dueDate", "isOpen", "submissionCount", "submissions"
    };
    private static readonly HashSet<string> SubmissionFields = new(StringComparer.Ordinal)
    {
        "studentCode", "status"
    };

    public GraphqlResponse Execute(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return Error("Truy van GraphQL khong duoc rong.");
        try
        {
            var parser = new QueryParser(query);
            var roots = parser.Parse();
            if (roots.Count == 0) return Error("Truy van khong co truong nao.");
            var data = new Dictionary<string, object?>();
            foreach (var root in roots)
            {
                if (root.Name != "assignments")
                    return Error($"Truong khong ho tro: {root.Name}.");
                var unknownArgument = root.Arguments.Keys.FirstOrDefault(k => k != "isOpen");
                if (unknownArgument is not null) return Error($"Tham so khong ho tro: {unknownArgument}.");
                if (root.Children.Count == 0) return Error("Truong assignments can co cac truong con.");
                var unknown = root.Children.FirstOrDefault(f => !AssignmentFields.Contains(f.Name));
                if (unknown is not null) return Error($"Truong khong ho tro: {unknown.Name}.");
                var scalarWithSelection = root.Children.FirstOrDefault(f => f.Name != "submissions" && f.Children.Count > 0);
                if (scalarWithSelection is not null)
                    return Error($"Truong {scalarWithSelection.Name} khong nhan truong con.");
                foreach (var submissionsField in root.Children.Where(f => f.Name == "submissions"))
                {
                    var unknownNestedArgument = submissionsField.Arguments.Keys.FirstOrDefault(k => k != "status");
                    if (unknownNestedArgument is not null)
                        return Error($"Tham so submissions khong ho tro: {unknownNestedArgument}.");
                }
                var filtered = assignments.AsEnumerable();
                if (root.Arguments.TryGetValue("isOpen", out var isOpen))
                {
                    if (isOpen is not bool flag) return Error("Tham so isOpen phai co gia tri true hoac false.");
                    filtered = filtered.Where(a => a.IsOpen == flag);
                }
                var rows = filtered.Select(a => ProjectAssignment(a, root.Children)).ToList();
                data[root.Alias] = rows;
            }
            return new GraphqlResponse(data);
        }
        catch (FormatException ex) { return Error(ex.Message); }
    }

    private static Dictionary<string, object?> ProjectAssignment(Assignment a, IReadOnlyList<Field> fields)
    {
        var result = new Dictionary<string, object?>();
        foreach (var f in fields)
        {
            object? value = f.Name switch
            {
                "id" => a.Id,
                "title" => a.Title,
                "description" => a.Description,
                "dueDate" => a.DueDate.ToString("yyyy-MM-dd"),
                "isOpen" => a.IsOpen,
                "submissionCount" => a.Submissions.Count,
                "submissions" => ProjectSubmissions(a.Submissions, f.Children, f.Arguments),
                _ => null
            };
            result[f.Alias] = value;
        }
        return result;
    }

    private static object ProjectSubmissions(IEnumerable<Submission> submissions, IReadOnlyList<Field> fields,
        IReadOnlyDictionary<string, object?> args)
    {
        if (fields.Count == 0) throw new FormatException("Truong submissions can co cac truong con.");
        if (fields.Any(f => f.Children.Count > 0))
            throw new FormatException("Truong submission khong nhan truong con.");
        var unknown = fields.FirstOrDefault(f => !SubmissionFields.Contains(f.Name));
        if (unknown is not null) throw new FormatException($"Truong khong ho tro trong submissions: {unknown.Name}.");
        if (args.TryGetValue("status", out var status))
        {
            if (status is not string filter) throw new FormatException("Tham so status phai la chuoi.");
            submissions = submissions.Where(s => string.Equals(s.Status, filter, StringComparison.OrdinalIgnoreCase));
        }
        return submissions.Select(s =>
        {
            var row = new Dictionary<string, object?>();
            foreach (var f in fields) row[f.Alias] = f.Name == "studentCode" ? s.StudentCode : s.Status;
            return row;
        }).ToList();
    }

    private static GraphqlResponse Error(string message) => new(null, [new GraphqlError(message)]);
}

internal sealed record Field(string Name, string Alias, Dictionary<string, object?> Arguments, List<Field> Children);

/// <summary>A deliberately small parser for the query subset used by this exercise.</summary>
internal sealed class QueryParser(string source)
{
    private int _position;

    public List<Field> Parse()
    {
        SkipSpace();
        if (PeekName() == "query") { ReadName(); SkipSpace(); if (Peek() != '{') ReadName(); }
        var fields = ParseSelectionSet();
        SkipSpace();
        if (_position != source.Length) throw Error("Co ky tu khong hop le sau truy van.");
        return fields;
    }

    private List<Field> ParseSelectionSet()
    {
        Expect('{'); var fields = new List<Field>(); SkipSpace();
        while (Peek() != '}')
        {
            if (Peek() == '\0') throw Error("Truy van thieu dau }.");
            var first = ReadName(); SkipSpace(); var name = first; var alias = first;
            if (TryRead(':')) { alias = first; name = ReadName(); SkipSpace(); }
            var args = TryRead('(') ? ParseArguments() : new Dictionary<string, object?>();
            SkipSpace(); var children = Peek() == '{' ? ParseSelectionSet() : [];
            fields.Add(new Field(name, alias, args, children)); SkipSpace();
        }
        Expect('}'); return fields;
    }

    private Dictionary<string, object?> ParseArguments()
    {
        var args = new Dictionary<string, object?>(StringComparer.Ordinal); SkipSpace();
        while (Peek() != ')')
        {
            var key = ReadName(); SkipSpace(); Expect(':'); SkipSpace();
            object? value = Peek() switch
            {
                '"' => ReadString(),
                't' when ReadKeyword("true") => true,
                'f' when ReadKeyword("false") => false,
                'n' when ReadKeyword("null") => null,
                '-' or >= '0' and <= '9' => ReadInteger(),
                _ => throw Error("Gia tri tham so khong hop le.")
            };
            args[key] = value; SkipSpace();
        }
        Expect(')'); return args;
    }

    private int ReadInteger()
    {
        var start = _position;
        if (PeekRaw() == '-') _position++;
        while (char.IsDigit(PeekRaw())) _position++;
        if (!int.TryParse(source[start.._position], out var value)) throw Error("So nguyen khong hop le.");
        return value;
    }
    private string ReadString()
    {
        var start = _position++;
        while (_position < source.Length)
        {
            if (source[_position] == '\\') { _position += 2; continue; }
            if (source[_position++] == '"')
            {
                try { return JsonSerializer.Deserialize<string>(source[start.._position])!; }
                catch (JsonException) { throw Error("Chuoi khong hop le."); }
            }
        }
        throw Error("Chuoi chua dong dau ngoac kep.");
    }
    private bool ReadKeyword(string word)
    {
        if (!source.AsSpan(_position).StartsWith(word, StringComparison.Ordinal)) return false;
        _position += word.Length; return true;
    }
    private string? PeekName()
    {
        SkipSpace(); var start = _position;
        while (char.IsLetterOrDigit(PeekRaw()) || PeekRaw() == '_') _position++;
        var value = source[start.._position]; _position = start;
        return value.Length == 0 ? null : value;
    }
    private string ReadName()
    {
        SkipSpace(); var start = _position;
        if (!(char.IsLetter(PeekRaw()) || PeekRaw() == '_')) throw Error("Mong doi ten truong.");
        _position++; while (char.IsLetterOrDigit(PeekRaw()) || PeekRaw() == '_') _position++;
        return source[start.._position];
    }
    private char Peek() { SkipSpace(); return _position < source.Length ? source[_position] : '\0'; }
    private bool TryRead(char ch) { SkipSpace(); if (PeekRaw() != ch) return false; _position++; return true; }
    private void Expect(char ch) { if (!TryRead(ch)) throw Error($"Mong doi ky tu '{ch}'."); }
    private char PeekRaw() => _position < source.Length ? source[_position] : '\0';
    private void SkipSpace() { while (_position < source.Length && (char.IsWhiteSpace(source[_position]) || source[_position] == ',')) _position++; }
    private FormatException Error(string message) => new($"{message} (vi tri {_position}).");
}
