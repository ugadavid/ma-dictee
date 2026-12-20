'use strict';
require('./browser.cjs')(async(page,m)=>{
  if(m.action==='tab'){
    const other=await page.context().newPage();
    await other.bringToFront();
    await other.waitForTimeout(200);
    await other.close();
    await page.bringToFront();
  }
  if(m.action==='photo')await page.screenshot({path:m.path,fullPage:true});
  return page.evaluate(({action,id})=>{
    if(action==='focus'){
      const f=document.getElementById(id);
      f.focus();
      if(id==='rich'){
        const s=getSelection(),node=f.lastChild;
        s.setBaseAndExtent(node,3,node,7);
      }else if(id==='trip')f.setSelectionRange(14,18,'backward');
      else if(id==='first')f.select();
      else if(id==='second')f.setSelectionRange(f.value.length,f.value.length);
    }
    return {trip:trip.value,first:first.value,second:second.value,rich:rich.innerHTML,
      submits:submits.textContent,caret:trip.selectionEnd,unchanged:!secret.value&&fixed.value==='Isère'};
  },m);
});
