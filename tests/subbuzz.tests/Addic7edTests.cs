using subbuzz.Providers;
using System.IO;
using System.Text;
using Xunit;

namespace subbuzz.tests
{
    public class Addic7edTests
    {
        [Fact]
        public void ParseShows_KeepsEveryIdOfADuplicateShowName()
        {
            // Excerpt of the Addic7ed home page show list, which lists this show twice (#49),
            // plus a repeated entry, whose id must be searched only once.
            const string html = @"<select name=""qsShow"" id=""qsShow"">
                <option value=""0"">[Select a TV Show]</option>
                <option value=""526"" >10 Things I Hate About You</option><option value=""9863"" >A Good Girl's Guide to Murder</option><option value=""9967"" >A Good Girl's Guide To Murder</option>
                <option value=""9967"" >A Good Girl's Guide To Murder</option>
                </select>";

            var shows = Addic7ed.ParseShows(new MemoryStream(Encoding.UTF8.GetBytes(html)));

            Assert.Equal(new[] { "9863", "9967" }, shows["A Good Girl's Guide To Murder"]);
            Assert.Equal(new[] { "526" }, shows["10 Things I Hate About You"]);
        }
    }
}
