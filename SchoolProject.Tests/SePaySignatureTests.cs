using Xunit;
using SchoolProject.Utilities;
public class SePaySignatureTests
{
    [Fact]
    public void SignsFieldsInCanonicalOrder()
    {
        var fields = new Dictionary<string,string> { ["currency"]="VND", ["merchant"]="demo", ["order_amount"]="100000" };
        Assert.Equal("ZR+Os7FaVeTlbbRDIgtbJzJwSsUYQwrNqCS+tVws7F8=", SePaySignature.CreateSignature(fields,"test-key"));
    }
    [Fact]
    public void IgnoresUnknownEmptyAndZeroFields()
    {
        var fields = new Dictionary<string,string> { ["merchant"]="demo" };
        var expected = SePaySignature.CreateSignature(fields,"test-key");
        fields["unknown"]="ignored"; fields["currency"]=""; fields["customer_id"]="0";
        Assert.Equal(expected, SePaySignature.CreateSignature(fields,"test-key"));
    }
    [Fact]
    public void ChangedAmountOrKeyChangesSignature()
    {
        var fields = new Dictionary<string,string> { ["order_amount"]="100000" };
        var expected = SePaySignature.CreateSignature(fields,"test-key");
        Assert.NotEqual(expected, SePaySignature.CreateSignature(fields,"other-key"));
        fields["order_amount"]="200000";
        Assert.NotEqual(expected, SePaySignature.CreateSignature(fields,"test-key"));
    }
}
