using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GaiaGames.Diagnostics.Tests
{
    public sealed class CsvLoggerTests
    {
        [Test]
        public void WriteTo_WritesHeaderAndRows_WithNaNAndUnsetAsEmpty()
        {
            var logger = new CsvLogger(new[] { "frame", "gpuMs", "other" }, 4);
            logger.BeginRow();
            logger.Set(0, 1);
            logger.Set(1, 2.5);
            logger.EndRow();
            logger.BeginRow();
            logger.Set(0, 2);
            logger.Set(1, double.NaN);
            logger.EndRow();

            Assert.That(Write(logger), Is.EqualTo("frame,gpuMs,other\n1,2.5,\n2,,\n"));
        }

        [Test]
        public void WriteTo_WithCommaDecimalCulture_UsesDotDecimal()
        {
            var logger = new CsvLogger(new[] { "frame", "gpuMs" }, 1);
            logger.BeginRow();
            logger.Set(0, 1);
            logger.Set(1, 2.5);
            logger.EndRow();

            CultureInfo previousCulture = CultureInfo.CurrentCulture;
            string text;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
                text = Write(logger);
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }

            Assert.That(text, Is.EqualTo("frame,gpuMs\n1,2.5\n"));
        }

        [Test]
        public void BeginRow_WhenFull_DropsRowAndCountsIt()
        {
            var logger = new CsvLogger(new[] { "frame" }, 1);
            logger.BeginRow();
            logger.Set(0, 1);
            logger.EndRow();
            logger.BeginRow();
            logger.Set(0, 2);
            logger.EndRow();

            Assert.That(logger.RowCount, Is.EqualTo(1));
            Assert.That(logger.DroppedRows, Is.EqualTo(1));
        }

        [Test]
        public void SetColumns_ReplacesTheLayout_AndClearsTheRows()
        {
            var logger = new CsvLogger(new[] { "a" }, 2);
            logger.BeginRow();
            logger.Set(0, 1);
            logger.EndRow();

            logger.SetColumns(new[] { "a", "b", "c" });
            logger.BeginRow();
            logger.Set(2, 3);
            logger.EndRow();
            logger.BeginRow();
            logger.Set(0, 4);
            logger.EndRow();

            Assert.That(logger.ColumnCount, Is.EqualTo(3));
            Assert.That(logger.CapacityRows, Is.EqualTo(2));
            Assert.That(Write(logger), Is.EqualTo("a,b,c\n,,3\n4,,\n"));
        }

        [Test]
        public void Record_DoesNotAllocate()
        {
            var logger = new CsvLogger(new[] { "frame", "gpuMs" }, 16);
            logger.BeginRow();
            logger.Set(0, 0);
            logger.EndRow();

            Assert.That(() =>
            {
                logger.BeginRow();
                logger.Set(0, 1);
                logger.Set(1, 2.5);
                logger.EndRow();
            }, Is.Not.AllocatingGCMemory());
        }

        private static string Write(CsvLogger logger)
        {
            var writer = new StringWriter { NewLine = "\n" };
            logger.WriteTo(writer);
            return writer.ToString();
        }
    }
}
