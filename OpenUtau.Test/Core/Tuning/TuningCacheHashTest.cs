using System.Linq;
using OpenUtau.Core.Pipeline;
using OpenUtau.Core.Render;
using Xunit;

namespace OpenUtau.Core.Tuning {
    public class TuningCacheHashTest {
        [Fact]
        public void PreEffectHashChangesWithExactPitch() {
            var (project, track, part) = PhraseSourceHashTest.BuildFixture();
            project.timeAxis.BuildSegments(project);
            ulong before = RenderPhrase.FromPart(project, track, part).First().preEffectHash;

            // Fine tuning changes the exact pitch but not the nearest sample tone.
            part.notes.First().tuning += 10;

            ulong after = RenderPhrase.FromPart(project, track, part).First().preEffectHash;
            Assert.NotEqual(before, after);
        }
    }
}
