namespace LocalStack.Client.Functional.Tests.Scenarios.SQS.Models;

// slopwatch-ignore: SW002 AutoFixture and JSON deserialize this model by reflection; remove if CA1812 recognizes those usages.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "AutoFixture and JSON construct this model by reflection, which CA1812 cannot see.")]
public class CommentModel
{
    public Guid MovieId { get; set; }

    public string? Comment { get; set; }

    public string? CreateDate { get; set; }

    public Guid CommentId { get; set; }
}
