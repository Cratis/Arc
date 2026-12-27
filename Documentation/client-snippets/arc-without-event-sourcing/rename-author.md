```csharp
using System.ComponentModel.DataAnnotations;

[Command]
[AllowAnonymous]
public record RenameAuthor([property: Key] AuthorId Id, AuthorName NewName)
{
    public Task Handle(Author author, IMongoCollection<Author> authors) =>
        authors.ReplaceOneAsync(_ => _.Id == author.Id, author with { Name = NewName });
}
```
