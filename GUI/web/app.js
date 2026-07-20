(function () {
  var pendingCallbacks = {};
  var reqId = 0;

  function post(cmd, extra) {
    return new Promise(function (resolve) {
      var id = ++reqId;
      pendingCallbacks[id] = resolve;
      var msg = Object.assign({ cmd: cmd, id: id }, extra || {});
      window.chrome.webview.postMessage(JSON.stringify(msg));
    });
  }

  window.chrome.webview.addEventListener('message', function (e) {
    var data = e.data;
    var obj = typeof data === 'string' ? JSON.parse(data) : data;
    if (obj && obj.id && pendingCallbacks[obj.id]) {
      pendingCallbacks[obj.id](obj);
      delete pendingCallbacks[obj.id];
    }
  });

  // ---- 标题栏 ----
  document.getElementById('titlebar').addEventListener('mousedown', function (e) {
    if (e.button === 0 && !e.target.closest('.titlebar-btn')) {
      post('dragStart');
    }
  });
  document.getElementById('btnMin').addEventListener('click', function () { post('minimize'); });
  document.getElementById('btnClose').addEventListener('click', function () { post('close'); });

  // ---- 主题切换 ----
  var btnTheme = document.getElementById('btnTheme');
  function applyTheme(theme) {
    document.documentElement.setAttribute('data-theme', theme);
    btnTheme.textContent = theme === 'light' ? '☾' : '☀';
    try { localStorage.setItem('theme', theme); } catch (e) {}
  }
  var savedTheme = 'dark';
  try { savedTheme = localStorage.getItem('theme') || 'dark'; } catch (e) {}
  applyTheme(savedTheme);
  btnTheme.addEventListener('click', function () {
    var current = document.documentElement.getAttribute('data-theme') || 'dark';
    applyTheme(current === 'light' ? 'dark' : 'light');
  });

  // ---- 导航切换 ----
  var navItems = document.querySelectorAll('.nav-item');
  navItems.forEach(function (btn) {
    btn.addEventListener('click', function () {
      navItems.forEach(function (b) { b.classList.remove('active'); });
      btn.classList.add('active');
      document.querySelectorAll('.panel').forEach(function (p) { p.classList.remove('active'); });
      document.getElementById('panel-' + btn.dataset.panel).classList.add('active');
      refreshStatus();
      if (btn.dataset.panel === 'devices') loadDevices();
    });
  });

  // ---- 状态刷新 ----
  function setDot(el, on) { el.classList.toggle('on', on); }

  function refreshStatus() {
    post('getStatus').then(function (r) {
      setDot(document.getElementById('dotTempOv'), r.tempRunning);
      setDot(document.getElementById('dotTemp'), r.tempRunning);
      var tempText = r.tempRunning ? '运行中，内置键盘已屏蔽' : '未运行，内置键盘正常';
      document.getElementById('lblTempOv').textContent = tempText;
      document.getElementById('lblTempOv').classList.toggle('on', r.tempRunning);
      document.getElementById('lblTemp').textContent = '状态：' + tempText;

      var btnTemp = document.getElementById('btnTempToggle');
      btnTemp.textContent = r.tempRunning ? '停止屏蔽' : '开启屏蔽';
      btnTemp.className = 'btn' + (r.tempRunning ? ' danger' : '');

      setDot(document.getElementById('dotPermOv'), r.permanentDisabled);
      setDot(document.getElementById('dotPerm'), r.permanentDisabled);
      var permText = r.permanentDisabled ? '已设置禁用（需重启后才会真正生效）' : '未禁用，内置键盘正常';
      document.getElementById('lblPermOv').textContent = permText;
      document.getElementById('lblPermOv').classList.toggle('on', r.permanentDisabled);
      document.getElementById('lblPerm').textContent = '状态：' + permText;

      var btnPerm = document.getElementById('btnPermToggle');
      btnPerm.textContent = r.permanentDisabled ? '恢复内置键盘（需重启）' : '永久禁用（需重启）';
      btnPerm.className = 'btn' + (r.permanentDisabled ? ' danger' : '');
    });
  }

  document.getElementById('btnRefreshOv').addEventListener('click', refreshStatus);
  document.getElementById('btnTempToggle').addEventListener('click', function () {
    post('toggleTemp').then(refreshStatus);
  });
  document.getElementById('btnPermToggle').addEventListener('click', function () {
    post('togglePermanent').then(refreshStatus);
  });
  document.getElementById('btnReboot').addEventListener('click', function () {
    post('reboot');
  });

  // ---- 设备列表 ----
  function loadDevices() {
    var body = document.getElementById('deviceTableBody');
    body.innerHTML = '<tr><td colspan="4" class="muted">正在读取...</td></tr>';
    post('getDevices').then(function (r) {
      body.innerHTML = '';
      (r.devices || []).forEach(function (d) {
        var tr = document.createElement('tr');
        var okClass = d.status === 'OK' ? '' : ' class="muted"';
        tr.innerHTML =
          '<td' + okClass + '>' + escapeHtml(d.status) + '</td>' +
          '<td' + okClass + '>' + escapeHtml(d.name) + '</td>' +
          '<td' + okClass + '>' + escapeHtml(d.id) + '</td>' +
          '<td class="tag">' + escapeHtml(d.tag) + '</td>';
        body.appendChild(tr);
      });
      if (!r.devices || r.devices.length === 0) {
        body.innerHTML = '<tr><td colspan="4" class="muted">未找到键盘设备</td></tr>';
      }
    });
  }
  document.getElementById('btnRefreshDevices').addEventListener('click', loadDevices);

  function escapeHtml(s) {
    return String(s == null ? '' : s).replace(/[&<>"']/g, function (c) {
      return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
    });
  }

  refreshStatus();
})();
