if (!TIMELINE.isMP)
{
   TIMELINE.lumenResizePreservingScroll = function(height)
   {
      var content = this.CONTENT;
      var preservedScrollY = content._y;
      content.BOUNDING_BOX._height = height;
      this.resetScroll = false;
      this.browser.RESIZE_WEBSITE();
      content._y = Math.max(Math.min(0, 627 - height), Math.min(0, preservedScrollY));
   };

   TIMELINE.lumenSyncHospitalContext = function()
   {
      var context = this.dataProviderUI[92];
      // A partial data refresh must not be treated as a hospital change.
      if (context == undefined || context.length < 4) return false;
      var signature = context.slice(0,4).join("|");
      if (signature != this.lumenHospitalContext)
      {
         this.lumenHospitalContext = signature;
         this.lumenPatientId = "";
         this.lumenAgendaPatientId = undefined;
         this.lumenAgendaConfirm = "";
         this.lumenAgendaOwner = "";
         this.lumenAgendaPage = 0;
         this.lumenAgendaOffset = 0;
         this.lumenPage = 0;
         this.lumenReport = -1;
         this.lumenExamKind = -1;
         this.lumenOpenSequence = this.dataProviderUI[93] == undefined ? undefined : this.dataProviderUI[93][0];
         this.lumenHomeSignature = undefined;
         this.lumenPatientsSignature = undefined;
         this.lumenAgendaSignature = undefined;
         this.CONTENT.lumenHospital.removeMovieClip();
         this.CONTENT.lumenPatients.removeMovieClip();
         this.CONTENT.lumenAgenda.removeMovieClip();
      }
      return context != undefined && context.length >= 4 && context[3] == 1;
   };
   TIMELINE.lumenHospitalName = function()
   {
      var context = this.dataProviderUI[92];
      return context != undefined && context.length >= 4 && context[3] == 1 ? String(context[1]) : "Sem plantão ativo";
   };
   TIMELINE.lumenSetPageButtons = function(page, pageButtons)
   {
      var content = this.CONTENT;
      var site = this;
      var clockFormat = new TextFormat("$Font2",14,0xFFFFFF,true);
      var header = content.lumenHeader;
      if (header == undefined || header.lumenPage != page)
      {
         header.removeMovieClip();
         header = content.createEmptyMovieClip("lumenHeader", content.getNextHighestDepth());
         header.lumenPage = page;
         header.onEnterFrame = function()
         {
            this._y = -this._parent._y;
            var hospitalName = site.lumenHospitalName();
            if (this.brand.text != hospitalName)
            {
               this.brand.text = hospitalName;
               this.brand.setTextFormat(new TextFormat("$Font2",15,0xFFFFFF,true));
            }
            var timeData = site.dataProviderUI[98];
            if (timeData != undefined && timeData.length >= 2)
            {
               var clockText = timeData[0] + "   |   " + timeData[1];
               if (this.clock.text != clockText)
               {
                  this.clock.text = clockText;
                  this.clock.setTextFormat(clockFormat);
               }
            }
         };
         header.beginFill(0x07372A);
         header.moveTo(0,0); header.lineTo(1280,0); header.lineTo(1280,64); header.lineTo(0,64); header.lineTo(0,0);
         header.endFill();
         header.beginFill(0xD1AD55);
         header.moveTo(0,61); header.lineTo(1280,61); header.lineTo(1280,64); header.lineTo(0,64); header.lineTo(0,61);
         header.endFill();
         this.lumenDrawLogo(header,"logo",95,8,42);
         header.createTextField("brand",header.getNextHighestDepth(),145,10,205,48);
         header.brand.multiline = true; header.brand.wordWrap = true; header.brand.selectable = false;
         header.brand.text = this.lumenHospitalName();
         header.brand.setTextFormat(new TextFormat("$Font2",15,0xFFFFFF,true));
         header.createTextField("clock",header.getNextHighestDepth(),898,17,300,32);
         header.clock.selectable = false; header.clock.multiline = false; header.clock.wordWrap = false;
         header.clock.defaultTextFormat = clockFormat;
         header.clock.text = "Carregando horário do hospital...";
         header.clock.setTextFormat(clockFormat);
         var names = ["Início", "Pacientes", "Agenda"];
         var icons = ["home", "person", "calendar"];
         var destinations = ["WWW_LUMENSANTE_COM", "WWW_LUMENSANTE_COM_S_PACIENTES", "WWW_LUMENSANTE_COM_S_AGENDA"];
         var ids = ["LUMEN", "PACIENTES", "AGENDA"];
         header.lumenButtons = [];
         var browser = this.browser;
         for (var i = 0; i < names.length; i++)
         {
            var x = 402 + i * 155;
            if (ids[i] == page)
            {
               var active = header.createEmptyMovieClip("active" + i, header.getNextHighestDepth());
               active.beginFill(0x1A604C); active.moveTo(x,8); active.lineTo(x+146,8); active.lineTo(x+146,54);
               active.lineTo(x,54); active.lineTo(x,8); active.endFill();
            }
            this.lumenDrawIcon(header,"navIcon" + i,icons[i],x + 12,22,18,0xFFFFFF);
            var button = header.attachMovie("button_WOMtextLink","nav" + i,header.getNextHighestDepth(),{_x:x + 12,_y:21});
            button.btnTxt.text = "     " + names[i]; button.btnTxt.autoSize = "left";
            button.offColour = 0xFFFFFF; button.onColour = 0xE2BD69; button.destination = destinations[i];
            button.buttonEvent = function() { browser.GO_TO_WEBPAGE(this.destination); };
            header.lumenButtons.push(button.btnTxt);
         }
      }
      header._y = -content._y;
      header.swapDepths(content.getNextHighestDepth());
      var contextData = this.dataProviderUI[92];
      var contextKey = contextData == undefined ? "" : contextData.slice(0,4).join("|");
      for (var buttonIndex = 0; buttonIndex < pageButtons.length; buttonIndex++)
      {
         var guardedButton = pageButtons[buttonIndex]._parent;
         if (guardedButton.lumenOriginalEvent == undefined)
         {
            guardedButton.lumenOriginalEvent = guardedButton.buttonEvent;
            guardedButton.lumenContextKey = contextKey;
            guardedButton.lumenSite = this;
            guardedButton.buttonEvent = function()
            {
               var currentContext = this.lumenSite.dataProviderUI[92];
               var currentKey = currentContext == undefined ? "" : currentContext.slice(0,4).join("|");
               if (currentKey != this.lumenContextKey) return;
               this.lumenOriginalEvent();
            };
         }
      }
      var preservedScrollY = content._y;
      this.resetScroll = false;
      this.browser.SET_PAGE_BUTTONS(header.lumenButtons.concat(pageButtons));
      content._y = preservedScrollY;
      header._y = -preservedScrollY;
   };
}
