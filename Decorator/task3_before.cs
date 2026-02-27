public class UppercaseRule : IRule
{
    public string Name => "UppercaseRule";
    public List<Finding> Check(string input)
    {
        return input == input.ToUpperInvariant()
        ? new List<Finding>()
        : new List<Finding> {
new Finding("UppercaseRule",
"Input is not uppercase") };
    }
}