'use strict'

// Electron work-area coordinates and BrowserWindow bounds are both in DIPs.
function initialWindowBounds({ x, y, width: availableWidth, height: availableHeight }) {
  const width = Math.min(1240, availableWidth)
  const height = Math.min(790, availableHeight)
  return {
    x: x + Math.floor((availableWidth - width) / 2),
    y: y + Math.floor((availableHeight - height) / 2),
    width,
    height,
    minWidth: Math.min(640, width),
    minHeight: Math.min(396, height)
  }
}

module.exports = { initialWindowBounds }
