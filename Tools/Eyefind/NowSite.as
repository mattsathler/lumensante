if (!TIMELINE.isMP)
{
   TIMELINE.lumenNowRole = "all";
   TIMELINE.lumenNowArea = "all";
   TIMELINE.lumenNowSituation = "all";
   TIMELINE.lumenNowSort = "name";
   TIMELINE.lumenNowSelected = "";

   // Return a complete, internally consistent capture or nothing. Never mix refreshes.
   TIMELINE.lumenReadNow = function()
   {
      var summary = this.dataProviderUI[89];
      var duty = this.dataProviderUI[92];
      if (summary == undefined || summary.length < 11 || summary[0] != 2603 ||
          duty == undefined || summary[9] != duty[0] || summary[2] < 0 || summary[2] > 1000) return undefined;
      var rows = [];
      var ids = {};
      for (var i = 0; i < summary[2]; i++)
      {
         var row = this.dataProviderUI[8000 + i];
         if (row == undefined || row.length < 20 || row[15] != summary[1] ||
             String(row[0]).length == 0 || ids["id:" + row[0]]) return undefined;
         ids["id:" + row[0]] = true;
         rows.push(row.slice());
      }
      return {summary:summary.slice(), rows:rows};
   };

   TIMELINE.lumenNowRows = function(rows)
   {
      var filtered = [];
      for (var i = 0; i < rows.length; i++)
      {
         var row = rows[i];
         if (this.lumenNowArea != "all" &&
             (this.lumenNowArea == "other" ? row[19] != "support" && row[19] != "unknown" : row[19] != this.lumenNowArea)) continue;
         if (this.lumenNowRole != "all" && row[2] != this.lumenNowRole) continue;
         var filter = this.lumenNowSituation;
         if (filter == "present" && row[12] != 1 || filter == "busy" && row[13] != 1 ||
             filter == "available" && row[11] != 1 || filter == "entering" && row[17] != 1 ||
             filter == "finishing" && row[17] != 3 || filter == "leaving" && row[17] != 4 ||
             filter == "scheduled" && row[17] != 0) continue;
         filtered.push(row);
      }
      var byEnd = this.lumenNowSort == "end";
      filtered.sort(function(a,b)
      {
         if (byEnd)
         {
            var ae = a[18] == "" ? 1e20 : Number(a[18]);
            var be = b[18] == "" ? 1e20 : Number(b[18]);
            if (ae != be) return ae < be ? -1 : 1;
         }
         var an = String(a[1]).toLowerCase();
         var bn = String(b[1]).toLowerCase();
         if (an != bn) return an < bn ? -1 : 1;
         return a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0;
      });
      return filtered;
   };

   TIMELINE.lumenRenderNow = function(newPage)
   {
      var site = this;
      var content = this.CONTENT;
      if (newPage)
      {
         // Require a new heartbeat after entering; cached slots do not prove freshness.
         this.lumenNowSequence = this.dataProviderUI[89] == undefined ? undefined : this.dataProviderUI[89][1];
         this.lumenNowReceivedAt = undefined;
         this.lumenNowCapture = undefined;
         this.lumenNowSignature = undefined;
      }
      var capture = this.lumenReadNow();
      if (capture != undefined && capture.summary[1] != this.lumenNowSequence)
      {
         this.lumenNowSequence = capture.summary[1];
         this.lumenNowReceivedAt = getTimer();
         this.lumenNowCapture = capture;
      }
      capture = this.lumenNowCapture;
      var fresh = capture != undefined && this.lumenNowReceivedAt != undefined &&
         getTimer() >= this.lumenNowReceivedAt && getTimer() - this.lumenNowReceivedAt < 5000;
      var duty = this.dataProviderUI[92];
      var usable = fresh && capture.summary[10] == 1 && duty != undefined && capture.summary[9] == duty[0];
      var rows = usable ? this.lumenNowRows(capture.rows) : [];
      var selected = undefined;
      if (usable)
      {
         for (var i = 0; i < capture.rows.length; i++)
            if (capture.rows[i][0] == this.lumenNowSelected) selected = capture.rows[i];
         if (this.lumenNowSelected != "" && selected == undefined) this.lumenNowSelected = "";
      }
      var signature = usable + "|" + this.lumenNowArea + "|" + this.lumenNowRole + "|" + this.lumenNowSituation + "|" + this.lumenNowSort + "|" + this.lumenNowSelected;
      if (usable)
      {
         signature += "|" + capture.summary.slice(2,8).join("|") + "|" + capture.summary[9];
         for (var i = 0; i < rows.length; i++) signature += "|" + rows[i].slice(0,15).join("|") + "|" + rows[i][19];
         if (selected != undefined) signature += "|detail:" + selected.slice(0,15).join("|") + "|" + selected[19];
      }
      if (!newPage && content.lumenNow != undefined && this.lumenNowSignature == signature)
      {
         if (usable)
         {
            content.lumenNow.updated.text = "Atualizado em " + capture.summary[8] + " · relógio do jogo";
            content.lumenNow.updated.setTextFormat(new TextFormat("$Font2",15,0xE2BD69,false));
         }
         return;
      }
      this.lumenNowSignature = signature;
      content.lumenLoading.removeMovieClip();
      content.lumenNow.removeMovieClip();
      var view = content.createEmptyMovieClip("lumenNow", content.getNextHighestDepth());
      view._x = 96;
      view._y = 74;
      view._xscale = 85;
      var browser = this.browser;
      var buttons = [];
      function box(x,y,w,h,color)
      {
         var c = view.createEmptyMovieClip("shape" + view.getNextHighestDepth(),view.getNextHighestDepth());
         c.beginFill(color); c.moveTo(x,y); c.lineTo(x+w,y); c.lineTo(x+w,y+h); c.lineTo(x,y+h); c.lineTo(x,y); c.endFill();
         return c;
      }
      function text(name,value,x,y,w,h,size,color,bold)
      {
         view.createTextField(name,view.getNextHighestDepth(),x,y,w,h);
         var t = view[name]; t.selectable = false; t.multiline = true; t.wordWrap = true;
         var format = new TextFormat("$Font2",size,color,bold);
         t.defaultTextFormat = format; t.text = value; t.setTextFormat(format);
      }
      function button(name,label,x,y,kind,value)
      {
         var c = view.attachMovie("button_WOMtextLink",name,view.getNextHighestDepth(),{_x:x,_y:y});
         c.btnTxt.text = label; c.btnTxt.autoSize = "left"; c.offColour = 0x17624D; c.onColour = 0xB48E45;
         c.kind = kind; c.value = value;
         c.buttonEvent = function()
         {
            // All interactions change local presentation only.
            if (this.kind == "area")
            {
               var options = ["all","clinic","ward","emergency","other"];
               var next = 0;
               for (var j = 0; j < options.length; j++) if (options[j] == site.lumenNowArea) next = (j + 1) % options.length;
               site.lumenNowArea = options[next];
            }
            else if (this.kind == "role")
            {
               var options = ["all","doctor","nurse","surgeon","reception"];
               var next = 0;
               for (var j = 0; j < options.length; j++) if (options[j] == site.lumenNowRole) next = (j + 1) % options.length;
               site.lumenNowRole = options[next];
            }
            else if (this.kind == "situation")
            {
               var options = ["all","present","busy","available","entering","finishing","leaving","scheduled"];
               var next = 0;
               for (var j = 0; j < options.length; j++) if (options[j] == site.lumenNowSituation) next = (j + 1) % options.length;
               site.lumenNowSituation = options[next];
            }
            else if (this.kind == "sort") site.lumenNowSort = site.lumenNowSort == "name" ? "end" : "name";
            else site.lumenNowSelected = this.value == site.lumenNowSelected ? "" : this.value;
            site.lumenRenderNow(false);
         };
         buttons.push(c.btnTxt);
      }
      var background = box(-96 / 0.85,-74,1280 / 0.85,814,0xEDF0ED);
      box(0,0,1280,150,0x07372A);
      text("title","Hospital Agora",30,18,1200,44,30,0xFFFFFF,true);
      text("subtitle","Equipe do Central Los Santos · acompanhamento em tempo real",30,65,1200,30,17,0xDFEAE4,false);
      text("updated",usable ? "Atualizado em " + capture.summary[8] + " · relógio do jogo" : "Dados atuais indisponíveis · aguardando atualização",30,105,1200,30,15,0xE2BD69,false);
      text("summary",usable ? "Presentes: " + capture.summary[3] + "     Em atividade: " + capture.summary[4] + "     Disponíveis: " + capture.summary[5] : "A conexão com os dados da equipe está indisponível.",30,168,1220,32,20,0x103A30,true);
      text("note",usable ? capture.summary[7] != 1 ? "Equipe de sessão: horários de escala indisponíveis." : capture.summary[6] != 1 ? "Relógio indisponível: horários de escala não podem ser confirmados." : "Escala, presença e disponibilidade são mostradas separadamente." : "Esta página será atualizada automaticamente quando os dados forem recebidos.",30,205,1220,32,15,0x526E61,false);
      var areaCounts = {clinic:[0,0],ward:[0,0],emergency:[0,0]};
      if (usable)
         for (var i = 0; i < capture.rows.length; i++)
         {
            var areaRow = capture.rows[i];
            var counts = areaCounts[areaRow[19]];
            if (counts != undefined)
            {
               if (areaRow[12] == 1) counts[0]++;
               if (areaRow[13] == 1) counts[1]++;
            }
         }
      var areas = [{key:"clinic",label:"Clínica",x:20},
         {key:"ward",label:"Enfermaria / Quartos",x:440},
         {key:"emergency",label:"Emergência",x:860}];
      for (var a = 0; a < areas.length; a++)
      {
         var areaCard = areas[a];
         box(areaCard.x,248,400,88,0xFFFFFF);
         text("areaTitle"+a,areaCard.label,areaCard.x+16,259,365,27,18,0x103A30,true);
         text("areaCount"+a,areaCard.key == "emergency" ? "Planejada · sem setor ativo" :
            usable ? areaCounts[areaCard.key][0] + " presentes · " + areaCounts[areaCard.key][1] + " em atividade" : "Dados indisponíveis",
            areaCard.x+16,294,365,27,14,0x526E61,false);
      }
      var areaLabel = this.lumenNowArea == "clinic" ? "Clínica" : this.lumenNowArea == "ward" ? "Enfermaria/Quartos" :
         this.lumenNowArea == "emergency" ? "Emergência" : this.lumenNowArea == "other" ? "Apoio / sem área" : "Todas";
      var roleLabel = this.lumenNowRole == "doctor" ? "Médicos" : this.lumenNowRole == "nurse" ? "Enfermagem" : this.lumenNowRole == "surgeon" ? "Cirurgiões" : this.lumenNowRole == "reception" ? "Recepção" : "Todas";
      var stateLabel = this.lumenNowSituation == "present" ? "Presentes" : this.lumenNowSituation == "busy" ? "Em atividade" : this.lumenNowSituation == "available" ? "Disponíveis" : this.lumenNowSituation == "entering" ? "Em chegada" : this.lumenNowSituation == "finishing" ? "Finalizando" : this.lumenNowSituation == "leaving" ? "Saindo" : this.lumenNowSituation == "scheduled" ? "Escalados sem presença" : "Todas";
      button("area","Área: " + areaLabel,30,365,"area","");
      button("role","Função: " + roleLabel,350,365,"role","");
      button("situation","Situação: " + stateLabel,650,365,"situation","");
      button("sort","Ordenar: " + (this.lumenNowSort == "name" ? "Nome" : "Fim do plantão"),1030,365,"sort","");
      var y = 415;
      if (selected != undefined)
      {
         box(20,y,1240,240,0xE5ECE7);
         text("detailName",selected[1] + " · " + selected[3],40,y+12,1140,60,22,0x103A30,true);
         text("detailTurn",selected[14] + " · " + selected[4] + " até " + selected[5] + " · " + selected[6],40,y+78,1160,30,16,0x526E61,false);
         var detailArea = selected[19] == "clinic" ? "Clínica" : selected[19] == "ward" ? "Enfermaria / Quartos" :
            selected[19] == "support" ? "Recepção / Apoio" : "Área não informada";
         text("detailState",selected[7] + " · " + detailArea + (selected[10] == 1 ? " (destino)" : "") + " · " +
            (selected[11] == 1 ? "Disponível para tarefas" : "Sem disponibilidade confirmada"),40,y+113,1160,30,16,0x526E61,false);
         text("detailActivity",selected[8],40,y+148,1160,30,18,0x103A30,true);
         text("detailPlace",(selected[10] == 1 ? "Destino: " : "Local: ") + selected[9],40,y+185,1160,40,16,0x526E61,false);
         y += 262;
      }
      if (rows.length == 0)
      {
         text("empty",usable ? "Nenhum funcionário corresponde aos filtros atuais." : "Aguardando informações atuais da equipe.",30,y+20,1200,60,20,0x526E61,false);
         y += 110;
      }
      if (rows.length > 0)
      {
         text("columnStaff","Funcionário e situação",36,y,320,28,15,0x526E61,true);
         text("columnTurn","Plantão e tempo restante",368,y,340,28,15,0x526E61,true);
         text("columnActivity","Atividade atual",730,y,500,28,15,0x526E61,true);
         y += 35;
      }
      for (var i = 0; i < rows.length; i++)
      {
         var row = rows[i];
         box(20,y,1240,142,i % 2 == 0 ? 0xFFFFFF : 0xF0F3F0);
         button("staff"+i,String(row[1]).length > 30 ? String(row[1]).substr(0,28) + "..." : row[1],36,y+10,"detail",row[0]);
         text("role"+i,row[3],36,y+42,305,25,15,0x526E61,false);
         var rowArea = row[19] == "clinic" ? "Clínica" : row[19] == "ward" ? "Enfermaria / Quartos" :
            row[19] == "support" ? "Recepção / Apoio" : "Área não informada";
         text("state"+i,row[7] + " · " + (row[10] == 1 ? "Destino: " : "") + rowArea,36,y+73,320,58,14,0x526E61,false);
         text("turn"+i,row[4] + " → " + row[5],368,y+12,340,30,16,0x103A30,true);
         text("remaining"+i,row[6],368,y+49,340,28,17,0x17624D,true);
         text("turnState"+i,row[14],368,y+86,340,30,14,0x526E61,false);
         text("activity"+i,row[8],730,y+12,500,54,17,0x103A30,true);
         text("place"+i,(row[10] == 1 ? "Destino: " : "Local: ") + row[9],730,y+70,500,54,15,0x526E61,false);
         y += 154;
      }
      text("footer","Consulta de informações · a equipe segue sua rotina durante a leitura",30,y+12,1200,32,15,0x526E61,false);
      var pageHeight = Math.max(740,74+y+150);
      background._height = pageHeight;
      this.lumenResizePreservingScroll(pageHeight);
      this.lumenSetPageButtons("AGORA",buttons);
      browser.SET_TITLEBAR_TEXT("Los Santos Medical Center · Hospital Agora");
      // Freshness must expire even when no UPDATE_TEXT arrives from the plugin.
      view.onEnterFrame = function()
      {
         if (site.lumenRenderedPage == "AGORA") site.lumenRenderNow(false);
      };
   };
}
