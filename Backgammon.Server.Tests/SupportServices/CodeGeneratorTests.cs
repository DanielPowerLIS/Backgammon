using System;
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.SupportServices
{
    [TestClass]
    public class CodeGeneratorTests
    {
        [TestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(6)]
        [DataRow(8)]
        [DataRow(32)]
        [DataRow(128)]
        public void Generate_RequestedLength_ReturnsExactLength(int length)
        {
            var generator = new CodeGenerator();

            string code = generator.Generate(length);

            Assert.AreEqual(length, code.Length);
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(8)]
        [DataRow(128)]
        public void Generate_ValidLength_UsesOnlyAllowedCharacters(int length)
        {
            var generator = new CodeGenerator();

            string code = generator.Generate(length);
            bool valid = code.All(character =>
                character >= 'A' && character <= 'Z' ||
                character >= '0' && character <= '9');

            Assert.IsTrue(valid);
        }

        [TestMethod]
        public void Generate_NegativeLength_ThrowsArgumentOutOfRange()
        {
            var generator = new CodeGenerator();

            Assert.Throws<ArgumentOutOfRangeException>(() => generator.Generate(-1));
        }
    }
}
