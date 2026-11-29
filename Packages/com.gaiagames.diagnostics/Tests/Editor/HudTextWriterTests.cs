using NUnit.Framework;

namespace GaiaGames.Diagnostics.Tests
{
    public sealed class HudTextWriterTests
    {
        private const string Red = HudTextWriter.RedTag;
        private const string End = HudTextWriter.EndColourTag;

        [TestCase(1.5f, 0f, "t 1.50 ms")]
        [TestCase(1.5f, 2f, "t 1.50 ms")]
        [TestCase(2.5f, 2f, "t " + Red + "2.50 ms" + End)]
        [TestCase(float.NaN, 2f, "t -")]
        public void AppendMs_FormatsAndColoursOverTheLimit(float valueMs, float limitMs, string expected)
        {
            var writer = new HudTextWriter();

            writer.AppendMs("t ", valueMs, limitMs);

            Assert.That(writer.ToString(), Is.EqualTo(expected));
        }

        [TestCase(5L, -1L, "n 5")]
        [TestCase(0L, 0L, "n 0")]
        [TestCase(3L, 0L, "n " + Red + "3" + End)]
        [TestCase(-1L, 0L, "n -")]
        public void AppendCount_FormatsAndColoursOverTheLimit(long count, long limit, string expected)
        {
            var writer = new HudTextWriter();

            writer.AppendCount("n ", count, limit);

            Assert.That(writer.ToString(), Is.EqualTo(expected));
        }

        [TestCase(-1L, "GC -")]
        [TestCase(0L, "GC 0 B")]
        [TestCase(128L, "GC " + Red + "128 B" + End)]
        public void AppendBytes_ShowsDashZeroOrRed(long bytes, string expected)
        {
            var writer = new HudTextWriter();

            writer.AppendBytes("GC ", bytes, 0);

            Assert.That(writer.ToString(), Is.EqualTo(expected));
        }

        [Test]
        public void GroupsAndRows_StartOnNewLines()
        {
            var writer = new HudTextWriter();

            writer.Append("header").BeginGroup("Group").BeginRow().Append("a").BeginRow().Append("b");

            Assert.That(writer.ToString(), Is.EqualTo("header\n\nGroup\n  a\n  b"));
        }

        [Test]
        public void AppendNumber_UsesDotDecimal()
        {
            System.Globalization.CultureInfo previous = System.Globalization.CultureInfo.CurrentCulture;
            var writer = new HudTextWriter();
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
                writer.AppendNumber(1.25f);
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = previous;
            }

            Assert.That(writer.ToString(), Is.EqualTo("1.25"));
        }
    }
}
