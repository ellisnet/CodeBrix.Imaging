================================================================================
EXTRAS-README: CodeBrix.Imaging
Samples, tools and other content in this repository that is not part of a
NuGet package
================================================================================

Everything that ships is in src/CodeBrix.Imaging. Non-package content consists
of the test project, documentation and optional JPEG XL fixture-maintenance
utilities in tools/jpeg-xl. Those utilities are not required to run the tests.

TEST PROJECT
============
    tests/CodeBrix.Imaging.Tests/

An xUnit v3 test project running on Microsoft.Testing.Platform (selected by
global.json at the repo root). It is not packed and is not published.

Beyond verifying the library, it doubles as the worked-example set for the
package: AGENT-README.txt's "WORKING EXAMPLES ON GITHUB" section maps each
feature area to the test file that exercises it. Anyone learning the API
should read those files.

    dotnet test --solution CodeBrix.Imaging.slnx

The same tests run in Visual Studio 2026 Test Explorer. JPEG XL acceptance
checks, including the optional playback timing gate, are in this test project.
See "JPEG XL TESTS AND FIXTURE TOOLS" in MAINTAINER-README.txt for commands
and environment-variable opt-ins.

NOTE: several tests write their output images to a scratch folder chosen at
compile time by a TESTING_ON_<OS>_<USER>_USER preprocessor constant (C:\Temp
unless the Debug configuration names another one), and they throw if that
folder does not exist. On Linux and macOS the simplest way is to run the test
executable from its output folder with a relative folder named `C:\Temp`
beside it. See the TESTING section of MAINTAINER-README.txt before running
the suite on a new machine.

OPTIONAL / EMBEDDED TEST DATA
=============================
    tests/CodeBrix.Imaging.Tests/SampleFiles/

The images and fonts listed below are embedded in the test assembly. JPEG XL
resources in JxlConformance and JxlSynthetic are copied to the test output
directory; ordinary tests read only those repository fixtures. External
reference tests are skipped unless explicitly enabled as documented above.

  Source images (one of each, in three formats, used across the manipulation,
  format-detection and export tests):
      test-image-01.bmp
      test-image-01.jpg
      test-image-01.png

  Byte-exact reference output for the 8bpp grayscale BMP export, covering
  each source format (BMP / JPG / PNG) and BmpIndexingMode (Normal /
  SystemDrawingCompatible), without a colour matrix and with each matrix
  (default, BT.601, BT.709, and a deliberately red-heavy custom matrix):
      ExportAs8bppGrayscaleBmp_*_reference.bmp

  These reference files are the specification for that exporter. Do not
  regenerate them casually — a diff there means the exporter's output changed.

  Most codec and metadata tests (PNG, PBM, TIFF, ICC profiles and others)
  need no sample files at all: they build their input bytes in code from the
  format specifications.

FONTS USED BY THE TESTS
=======================
    tests/CodeBrix.Imaging.Tests/SampleFiles/fonts/

  Roboto-Regular.ttf
      A plain TrueType face; the default font for the text-rendering tests.
  Nabla-Regular-VariableFont_EDPT_EHLT.ttf
      A variable font, used to exercise variable-font loading.
  NotoColorEmoji-Regular.ttf
      A colour (COLR/CPAL) font, used to exercise colour-glyph rendering and
      the forceMonoColor switch on DrawText.
  RobotoVariable/Roboto.ttf (with OFL.txt)
      A TrueType variable font (wght and wdth axes; avar, gvar, HVAR and
      GPOS variations), used by the variable-font and TextShaper tests.
  SourceCodeProCff2/SourceCodeVF-Upright.otf (with LICENSE.md)
  SourceSerif4Cff2/SourceSerif4Variable-Roman.otf (with LICENSE.md)
      CFF2 variable fonts (one and two axes; blend, HVAR, MVAR and GPOS
      variations), used by the variable-font tests.

Each font in its own folder keeps its licence file beside it; see
THIRD-PARTY-NOTICES.txt for their sources. None of the test fonts is ever
packed into the NuGet package.

They are embedded so the text tests run on hosts with no system fonts
installed. Tests that specifically need SYSTEM fonts skip themselves when the
host has none, which is normal on minimal containers and CI images.

DOCUMENTATION FILES
===================
Not extras exactly, but for completeness: README.md, AGENT-README.txt,
MAINTAINER-README.txt, EXTRAS-README.txt and README-INDEX.txt at the repo
root are documentation. See README-INDEX.txt for the map.

The README.md files under src/CodeBrix.Imaging/ are vendored upstream
notes that came with the forked source. They are not part of this
repository's documentation set and are deliberately left as their original
authors wrote them.

================================================================================
