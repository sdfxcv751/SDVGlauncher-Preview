const {contextBridge,ipcRenderer}=require('electron')
contextBridge.exposeInMainWorld('sdvg',{
  send:(action,value='')=>ipcRenderer.send('command',action,value),
  readPassport:()=>ipcRenderer.invoke('passport.read'),
  savePassport:data=>ipcRenderer.invoke('passport.save',data),
  getZoom:()=>ipcRenderer.invoke('ui.zoom.get'),
  observeZoom:callback=>{
    if(typeof callback!=='function')return ()=>{}
    const update=(_,factor)=>{
      if(typeof factor==='number' && factor>=0.8 && factor<=1.4)callback(factor)
    }
    ipcRenderer.on('ui.zoom.changed',update)
    return ()=>ipcRenderer.removeListener('ui.zoom.changed',update)
  },
  java:()=>ipcRenderer.invoke('java'),
  observeWindowMode:callback=>{
    if(typeof callback!=='function')return ()=>{}
    const update=(_,mode)=>{
      if(mode==='edge'||mode==='window')callback(mode)
    }
    ipcRenderer.on('ui.windowMode',update)
    return ()=>ipcRenderer.removeListener('ui.windowMode',update)
  },
  subscribe:callback=>{
    let received=false
    const handler=(_,state)=>{received=true;callback(state)}
    ipcRenderer.on('state',handler)
    ipcRenderer.invoke('snapshot').then(s=>{if(s&&!received)callback(s)})
    return ()=>ipcRenderer.removeListener('state',handler)
  }
})