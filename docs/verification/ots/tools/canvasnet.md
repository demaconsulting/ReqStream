## CanvasNet Verification

This document provides the verification evidence for the `CanvasNet` OTS software item.

### Required Functionality

The CanvasNet tool renders the README hero image from its SVG source and compares images, which
`docs/images/render-hero.ps1` uses to draw the hero image and to check that the committed image is current.

### Verification Approach

The CI build-docs job (Windows) runs `dotnet canvasnet --validate --results artifacts/canvasnet-self-validation.trx`
before the first document is compiled, exercising the tool's built-in self-validation suite and recording the
results for ReqStream. The job then runs `pwsh docs/images/render-hero.ps1 -Check`, which uses the render and
compare features on the real hero image: it draws `docs/images/hero.svg` again and compares it with the committed
`hero.png`, failing the build when they differ. A passing job is evidence that both features work against the
repository's own drawing.

### Test Environment

The CI build-docs job (Windows) with the tool restored from the tool manifest.

### Acceptance Criteria

- The self-validation step exits with code 0 and every named test passes.
- The requirement `ReqStream-OTS-CanvasNet-Render` is linked to its named tests in the ReqStream trace matrix.

### Test Scenarios

**SVG rendering**: CanvasNet shall render to SVG. This scenario is confirmed by `CanvasNetTool_RenderSvg`.

**PNG rendering**: CanvasNet shall render to PNG at the requested size. This scenario is confirmed by
`CanvasNetTool_RenderPng`.

**Image comparison**: CanvasNet shall compare two images against thresholds. This scenario is confirmed by
`CanvasNetTool_Compare`.
