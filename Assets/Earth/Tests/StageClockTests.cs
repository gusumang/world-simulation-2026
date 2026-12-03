using NUnit.Framework;

namespace Earth.Unity.Tests
{
    public class StageClockTests
    {
        [Test]
        public void Format_YearStart() => Assert.AreEqual("2000년 1월 1일 00:00", StageClock.Format(2000.0));

        [Test]
        public void Format_OneHour() => Assert.AreEqual("2000년 1월 1일 01:00", StageClock.Format(2000 + 1.0 / 8760));

        [Test]
        public void Format_February() => Assert.AreEqual("2000년 2월 1일 00:00", StageClock.Format(2000 + 31.0 / 365));

        [Test]
        public void Format_LastMinute() => Assert.AreEqual("2000년 12월 31일 23:59", StageClock.Format(2000 + (525600 - 1) / 525600.0));

        [Test]
        public void Format_RoundsToMinute() => Assert.AreEqual("2001년 1월 1일 00:00", StageClock.Format(2000.9999999999));

        [Test]
        public void Format_NegativeYear() => Assert.AreEqual("-1년 7월 2일 12:00", StageClock.Format(-0.5));
    }
}
