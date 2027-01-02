const {app,BrowserWindow,ipcMain,dialog,nativeTheme,screen} = require('electron')
const {spawn} = require('node:child_process')
const path = require('node:path')
const { cleanPassport, encodePassport } = require('./passport.js')
const readline = require('node:readline')
const fs = require('node:fs')
const { watchStartup } = require('./startup-watch.cjs')
const { initialWindowBounds } = require('./window-bounds.cjs')
const { bindZoom } = require('./zoom.cjs')
const smokePath = process.env.SDVG_CI_SMOKE_RESULT
const test = process.env.CI === 'true' && Boolean(smokePath) && process.argv.includes('--sdvg-ci-smoke')
const report = message => { if (test) fs.writeFileSync(smokePath, message, 'utf8') }
if (test && process.platform !== 'win32') app.disableHardwareAcceleration()
if (test && process.env.SDVG_CI_PROFILE) app.setPath('userData', process.env.SDVG_CI_PROFILE)
let window,host,current,closing=false
const actions = new Set('market.install market.search market.type market.more market.info market.sort create launch cancel stop logs folder backup select save add profile import catalog packs account advanced delete copy backups presets refresh screens resources shaders edit'.split(' '))
if (!app.requestSingleInstanceLock()) app.exit(0)
app.on('second-instance',()=>{if (window && !window.isDestroyed()) { window.restore(); window.focus() }})
app.on('window-all-closed',()=>app.quit())

app.whenReady().then(async()=>{
  const packaged = app.isPackaged || path.resolve(__dirname) === path.resolve(process.resourcesPath, 'app')
  const root=packaged?path.join(__dirname,'backend'):path.resolve(__dirname,'../SDVGLauncher/bin/Release/net10.0')
  window=new BrowserWindow({frame:false,roundedCorners:true,thickFrame:true,resizable:true,...initialWindowBounds(screen.getPrimaryDisplay().workArea),show:false,
    autoHideMenuBar:true,backgroundColor:'#171119',icon:path.join(__dirname,'logo.png'),
    webPreferences:{preload:path.join(__dirname,'preload.js'),sandbox:true,contextIsolation:true,nodeIntegration:false}})
  if(!test) window.once('ready-to-show',()=>window.show())
  const zoomPath = path.join(app.getPath('userData'), 'ui-zoom.json')
  const zoom = bindZoom(window.webContents, {
    read: () => JSON.parse(fs.readFileSync(zoomPath, 'utf8')),
    write: zoom => fs.writeFileSync(zoomPath, JSON.stringify(zoom), 'utf8')
  }, factor => window.webContents.send('ui.zoom.changed', factor))
  const shapeChanged=()=>{
    if(!window?.isDestroyed()&&!window.webContents.isDestroyed())
      window.webContents.send('ui.windowMode',window.isMaximized()||window.isFullScreen()?'edge':'window')
  }
  window.webContents.on('did-finish-load',shapeChanged)
  for(const event of ['maximize','unmaximize','enter-full-screen','leave-full-screen'])
    window.on(event,shapeChanged)
  window.webContents.setWindowOpenHandler(()=>({action:'deny'}))
  window.webContents.on('will-navigate',e=>e.preventDefault())
  window.webContents.session.setPermissionRequestHandler((_c,_p,reply)=>reply(false))
  function send(action,value=''){
    if(host?.stdin?.writable) host.stdin.write(JSON.stringify({action,value})+'\n')
  }
  ipcMain.on('command',(e,action,value)=>{
    if(e.sender!==window.webContents || e.senderFrame!==window.webContents.mainFrame)return
    if(action==='ui.zoom') return zoom.change(value)
    if(action==='ui.theme') {
      if(value!=='rose' && value!=='night')return
      nativeTheme.themeSource=value==='rose'?'light':'dark'
      window.setBackgroundColor(value==='rose'?'#fff7fa':'#171119')
      return
    }
    if(action==="close")return window.close()
    if(action==="minimize")return window.minimize()
    if(action==="maximize")return window.isMaximized()?window.unmaximize():window.maximize()
    if(!actions.has(action) || typeof value!=='string' || value.length>16384)return
    send(action,value)
  })
  const isRenderer = e => e.sender === window.webContents && e.senderFrame === window.webContents.mainFrame
  let pendingPassport, passportRequest = 0
  ipcMain.handle('passport.read', e => {
    if (!isRenderer(e) || pendingPassport) return { error: 'Подожди, идёт проверка сборки.' }
    return new Promise(resolve => {
      const id = String(++passportRequest)
      const timeout = setTimeout(() => { pendingPassport = null; resolve({ error: 'Не удалось прочитать сборку. Попробуй ещё раз.' }) }, 8000)
      pendingPassport = { id, timeout, resolve }
      send('passport', id)
    })
  })
  ipcMain.handle('passport.save', async (e, supplied) => {
    if (!isRenderer(e)) return false
    const encoded = encodePassport(supplied)
    const dest = await dialog.showSaveDialog(window, { title:'Сохранить паспорт сборки', defaultPath:'sdvg-build-passport.json',
      filters:[{ name:'Паспорт сборки (JSON)', extensions:['json'] }] })
    if (dest.canceled || !dest.filePath) return false
    await fs.promises.writeFile(dest.filePath, encoded, 'utf8')
    return true
  })
  ipcMain.handle('ui.zoom.get',e=>isRenderer(e)?zoom.get():undefined)
  ipcMain.handle('snapshot',e=>isRenderer(e)?current:undefined)
  ipcMain.handle('java',async e=>{
    if(!isRenderer(e))return
    const result=await dialog.showOpenDialog(window,{properties:['openFile'],...(process.platform==='win32'?{filters:[{name:'Java',extensions:['exe']}]}:{})})
    return result.filePaths[0]
  })
  let stopStartupWatch = () => {}
  window.on('close',e=>{
    if(closing)return
    if(current?.catalog?.isInstalling || current?.dialogPending&&!current?.isBusy){e.preventDefault();return}
    if(current?.isBusy && dialog.showMessageBoxSync(window,{message:'Прервать операцию и выйти?',buttons:['Остаться','Выйти']})===0){e.preventDefault();return}
    closing=true
    stopStartupWatch()
    send('cancel'); send('quit'); host?.stdin?.end()
  })
  const backendExe = path.join(root, process.platform === 'win32' ? 'SDVGLauncher.exe' : 'SDVGLauncher')
  host=spawn(packaged?backendExe:'dotnet',
    packaged?['--electron']:[path.join(root,'SDVGLauncher.dll'),'--electron'],{cwd:root,windowsHide:true})
  // Pearl White: suppress only Avalonia's tiny, non-interactive backend window.
  // This child helper exits immediately after checking the exact bridge process.
  const bridgeVisual = path.join(__dirname, 'pearl-bridge-visual.exe')
  if (app.isPackaged && process.platform === 'win32' && host.pid && fs.existsSync(bridgeVisual)) {
    const visualFix = spawn(bridgeVisual, [String(host.pid)], {windowsHide:true, stdio:'ignore'})
    visualFix.on('error', () => {})
    visualFix.unref()
  }
  function failed(stalled = false){
    if(closing)return
    closing=true
    stopStartupWatch()
    if(stalled) host.kill()
    const message = stalled
      ? 'Лаунчер не запустился за 30 секунд. Закрой это сообщение и попробуй открыть SDVGlauncher ещё раз.'
      : 'Не удалось запустить ядро. Проверь, что архив распакован полностью и файлы приложения не перемещены по отдельности.'
    if(test) report(message)
    else dialog.showErrorBox('SDVGlauncher',message)
    app.exit(1)
  }
  const exited = (detail, signal) => {
    if (test) console.error('Backend stopped:', typeof detail === 'object' && detail?.code ? detail.code : detail, signal ?? '', 'packaged=', packaged)
    failed()
  }
  host.on('error',exited);host.on('exit',exited);host.stdin.on('error',exited)
  stopStartupWatch = watchStartup(() => failed(true))
  host.stderr.on('data',data=>console.error(data.toString().slice(0,300)))
  readline.createInterface({input:host.stdout}).on('line',line=>{
    if (!closing && line.startsWith('SDVG-PASSPORT:')) {
      try {
        const reply = JSON.parse(line.slice('SDVG-PASSPORT:'.length))
        if (!pendingPassport || pendingPassport.id !== reply.id) return
        clearTimeout(pendingPassport.timeout)
        const { resolve } = pendingPassport
        pendingPassport = null
        if (reply.error) return resolve({ error: reply.error })
        try { resolve({ build: cleanPassport(reply.build) }) }
        catch { resolve({ error: 'В сборке есть неподдерживаемое имя или версия.' }) }
      } catch { /* malformed message: bounded request timeout */ }
      return
    }
    if(!line.startsWith('SDVG:')||closing)return
    try {
      const snapshot=JSON.parse(line.slice(5))
      if(!snapshot || typeof snapshot!=='object' || Array.isArray(snapshot))return
      current=snapshot
      stopStartupWatch()
      if(!window.isDestroyed())window.webContents.send('state',current)
    } catch(error) { console.error('Invalid backend message',error.message) }
  })
  try { await window.loadFile('index.html') }
  catch (error) {
    if (test) console.error('Renderer did not load:', error.code ?? error.message)
    failed()
    return
  }
  if(test) {
    try {
      await require('./packaged-smoke.cjs')(window)
      report('PASS startup, backend state, theme toggle, zoom controls')
      window.close()
    } catch (error) {
      report(String(error))
      closing=true
      stopStartupWatch()
      host?.stdin?.end()
      app.exit(1)
    }
  }
})