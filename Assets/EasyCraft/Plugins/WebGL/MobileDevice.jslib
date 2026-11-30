mergeInto(LibraryManager.library, {
  EasyCraft_IsMobileDevice: function () {
    var ua = navigator.userAgent || '';
    var ipad = /Macintosh|MacIntel/.test(ua + ' ' + navigator.platform) && navigator.maxTouchPoints > 1;
    return /Android|iPhone|iPad|iPod|Mobile|Tablet/i.test(ua) || ipad ? 1 : 0;
  },
  EasyCraft_ConfigureTouchCanvas: function () {
    var canvas = Module['canvas'];
    if (!canvas) return;
    canvas.style.touchAction = 'none';
    canvas.style.userSelect = 'none';
    canvas.style.webkitUserSelect = 'none';
    canvas.style.webkitTouchCallout = 'none';
  }
});
