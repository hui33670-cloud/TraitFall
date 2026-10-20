import os

svg_content = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 5840 1200" width="5840" height="1200" style="background:#0a0807; font-family:'Pretendard', 'Apple SD Gothic Neo', sans-serif;">
  <defs>
    <!-- Dark Gradients -->
    <linearGradient id="bgDungeon" x1="0%" y1="0%" x2="100%" y2="100%">
      <stop offset="0%" stop-color="#14100D"/>
      <stop offset="50%" stop-color="#0B0908"/>
      <stop offset="100%" stop-color="#050403"/>
    </linearGradient>
    <radialGradient id="torchGlow" cx="50%" cy="50%" r="50%">
      <stop offset="0%" stop-color="#FF7A00" stop-opacity="0.45"/>
      <stop offset="50%" stop-color="#FF4800" stop-opacity="0.15"/>
      <stop offset="100%" stop-color="#000000" stop-opacity="0"/>
    </radialGradient>
    <radialGradient id="cyanRuneGlow" cx="50%" cy="50%" r="50%">
      <stop offset="0%" stop-color="#00F0FF" stop-opacity="0.4"/>
      <stop offset="60%" stop-color="#0088FF" stop-opacity="0.1"/>
      <stop offset="100%" stop-color="#000000" stop-opacity="0"/>
    </radialGradient>

    <!-- Metal & Gold Gradients -->
    <linearGradient id="goldTrim" x1="0%" y1="0%" x2="100%" y2="100%">
      <stop offset="0%" stop-color="#FFF3B0"/>
      <stop offset="25%" stop-color="#D4AF37"/>
      <stop offset="50%" stop-color="#AA7C11"/>
      <stop offset="75%" stop-color="#E5C158"/>
      <stop offset="100%" stop-color="#845908"/>
    </linearGradient>
    <linearGradient id="ironTrim" x1="0%" y1="0%" x2="0%" y2="100%">
      <stop offset="0%" stop-color="#555860"/>
      <stop offset="50%" stop-color="#2D3037"/>
      <stop offset="100%" stop-color="#181A1D"/>
    </linearGradient>
    <linearGradient id="stoneSlab" x1="0%" y1="0%" x2="0%" y2="100%">
      <stop offset="0%" stop-color="#2C2420"/>
      <stop offset="100%" stop-color="#181310"/>
    </linearGradient>
    <linearGradient id="activeObsidian" x1="0%" y1="0%" x2="0%" y2="100%">
      <stop offset="0%" stop-color="#0F1E26"/>
      <stop offset="100%" stop-color="#060C10"/>
    </linearGradient>
    <linearGradient id="cyanBorder" x1="0%" y1="0%" x2="100%" y2="100%">
      <stop offset="0%" stop-color="#A5F8FF"/>
      <stop offset="50%" stop-color="#00D4FF"/>
      <stop offset="100%" stop-color="#005B99"/>
    </linearGradient>

    <!-- Drop Shadows -->
    <filter id="shadow" x="-20%" y="-20%" width="140%" height="140%">
      <feDropShadow dx="0" dy="6" stdDeviation="8" flood-color="#000" flood-opacity="0.7"/>
    </filter>
    <filter id="glowGold" x="-30%" y="-30%" width="160%" height="160%">
      <feDropShadow dx="0" dy="0" stdDeviation="6" flood-color="#D4AF37" flood-opacity="0.6"/>
    </filter>
    <filter id="glowCyan" x="-30%" y="-30%" width="160%" height="160%">
      <feDropShadow dx="0" dy="0" stdDeviation="8" flood-color="#00E5FF" flood-opacity="0.7"/>
    </filter>
  </defs>

  <!-- ========================================================================= -->
  <!-- FRAME 1: ?섏쟾 硫붿씤 ??댄? ?붾㈃ (1920 x 1080)                               -->
  <!-- ========================================================================= -->
  <g id="1_Title_Screen" transform="translate(0, 0)">
    <!-- Canvas BG -->
    <rect width="1920" height="1080" fill="url(#bgDungeon)"/>
    <rect width="1920" height="1080" fill="#000000" opacity="0.4"/>
    
    <!-- Stone Archway Decorative Background -->
    <path d="M 160,1080 L 160,340 C 160,180 480,80 960,80 C 1440,80 1760,180 1760,340 L 1760,1080 Z" fill="none" stroke="#251E1A" stroke-width="32" opacity="0.6"/>
    <path d="M 220,1080 L 220,360 C 220,220 520,130 960,130 C 1400,130 1700,220 1700,360 L 1700,1080 Z" fill="none" stroke="#1B1512" stroke-width="16" opacity="0.5"/>

    <!-- Torch Ambient Glows -->
    <circle cx="380" cy="540" r="320" fill="url(#torchGlow)"/>
    <circle cx="1540" cy="540" r="320" fill="url(#torchGlow)"/>

    <!-- Left / Right Torch Brackets -->
    <g transform="translate(360, 500)">
      <rect x="0" y="0" width="36" height="120" rx="4" fill="url(#ironTrim)"/>
      <path d="M -15,0 L 51,0 L 40,-40 L -4,-40 Z" fill="url(#ironTrim)"/>
      <ellipse cx="18" cy="-35" rx="14" ry="24" fill="#FF8800" filter="url(#glowGold)"/>
      <ellipse cx="18" cy="-30" rx="8" ry="16" fill="#FFEE88"/>
    </g>
    <g transform="translate(1524, 500)">
      <rect x="0" y="0" width="36" height="120" rx="4" fill="url(#ironTrim)"/>
      <path d="M -15,0 L 51,0 L 40,-40 L -4,-40 Z" fill="url(#ironTrim)"/>
      <ellipse cx="18" cy="-35" rx="14" ry="24" fill="#FF8800" filter="url(#glowGold)"/>
      <ellipse cx="18" cy="-30" rx="8" ry="16" fill="#FFEE88"/>
    </g>

    <!-- Top Ornate Gothic Winged Banner -->
    <g transform="translate(960, 240)">
      <!-- Left Wing -->
      <path d="M -140,-10 C -260,-40 -380,-10 -460,30 C -410,45 -340,35 -260,20 C -320,50 -380,75 -420,100 C -360,95 -300,75 -240,55 C -280,85 -310,110 -340,135 C -280,115 -200,80 -140,50 Z" fill="url(#goldTrim)" filter="url(#shadow)"/>
      <!-- Right Wing -->
      <path d="M 140,-10 C 260,-40 380,-10 460,30 C 410,45 340,35 260,20 C 320,50 380,75 420,100 C 360,95 300,75 240,55 C 280,85 310,110 340,135 C 280,115 200,80 140,50 Z" fill="url(#goldTrim)" filter="url(#shadow)"/>
      
      <!-- Central Banner Plaque -->
      <rect x="-300" y="-55" width="600" height="110" rx="12" fill="url(#stoneSlab)" stroke="url(#goldTrim)" stroke-width="4" filter="url(#shadow)"/>
      <rect x="-285" y="-43" width="570" height="86" rx="8" fill="none" stroke="url(#goldTrim)" stroke-width="1.5" stroke-dasharray="8,4" opacity="0.7"/>

      <!-- Center Gem Socket -->
      <circle cx="0" cy="-55" r="14" fill="#8B0000" stroke="url(#goldTrim)" stroke-width="3" filter="url(#glowGold)"/>
      <circle cx="0" cy="-55" r="7" fill="#FF4444"/>

      <!-- Title Text -->
      <text x="0" y="18" font-size="58" font-weight="900" fill="url(#goldTrim)" text-anchor="middle" letter-spacing="4" filter="url(#shadow)">TRAIT FALL</text>
    </g>

    <!-- Subtitle -->
    <text x="960" y="340" font-size="20" font-weight="700" fill="#D2B48C" text-anchor="middle" letter-spacing="2">~ 猷ъ쓽 ?ъ뿰 (The Runic Dungeon Abyss) ~</text>

    <!-- Menu Buttons -->
    <g id="Menu_Buttons" transform="translate(770, 480)">
      <!-- Button 1: Dungeon Enter -->
      <g transform="translate(0, 0)">
        <rect width="380" height="66" rx="8" fill="url(#stoneSlab)" stroke="url(#goldTrim)" stroke-width="2.5" filter="url(#shadow)"/>
        <line x1="16" y1="5" x2="364" y2="5" stroke="url(#goldTrim)" stroke-width="2" opacity="0.8"/>
        <line x1="16" y1="61" x2="364" y2="61" stroke="url(#goldTrim)" stroke-width="1.5" opacity="0.5"/>
        <circle cx="34" cy="33" r="6" fill="#D4AF37"/>
        <circle cx="346" cy="33" r="6" fill="#D4AF37"/>
        <text x="190" y="42" font-size="21" font-weight="800" fill="#FFF2CC" text-anchor="middle">?섏쟾 ?먰뿕 (?ㅽ뀒?댁? ?좏깮)</text>
      </g>

      <!-- Button 2: Continue -->
      <g transform="translate(0, 84)">
        <rect width="380" height="58" rx="8" fill="url(#stoneSlab)" stroke="#38B000" stroke-width="2" filter="url(#shadow)"/>
        <line x1="16" y1="5" x2="364" y2="5" stroke="#70E000" stroke-width="1.5" opacity="0.8"/>
        <circle cx="34" cy="29" r="5" fill="#70E000"/>
        <circle cx="346" cy="29" r="5" fill="#70E000"/>
        <text x="190" y="36" font-size="19" font-weight="700" fill="#E8F5E9" text-anchor="middle">?댁뼱?섍린 (5痢??꾩쟾)</text>
      </g>

      <!-- Button 3: Reset -->
      <g transform="translate(0, 160)">
        <rect width="380" height="52" rx="8" fill="url(#stoneSlab)" stroke="#9E2A2B" stroke-width="1.5" filter="url(#shadow)"/>
        <text x="190" y="33" font-size="17" font-weight="600" fill="#FFCDD2" text-anchor="middle">吏꾪뻾??珥덇린??(1痢듬???</text>
      </g>

      <!-- Button 4: Quit -->
      <g transform="translate(0, 230)">
        <rect width="380" height="52" rx="8" fill="url(#stoneSlab)" stroke="url(#ironTrim)" stroke-width="1.5" filter="url(#shadow)"/>
        <text x="190" y="33" font-size="17" font-weight="600" fill="#CFD8DC" text-anchor="middle">寃뚯엫 醫낅즺</text>
      </g>
    </g>
  </g>

  <!-- ========================================================================= -->
  <!-- FRAME 2: 32媛??ㅽ뀒?댁? ?좏깮 李?(4x8 洹몃━?? (1920 x 1080)                  -->
  <!-- ========================================================================= -->
  <g id="2_Stage_Select_Screen" transform="translate(1960, 0)">
    <!-- Canvas BG -->
    <rect width="1920" height="1080" fill="url(#bgDungeon)"/>
    <rect width="1920" height="1080" fill="#000000" opacity="0.5"/>

    <!-- Subtle Arcane Circle on Floor -->
    <circle cx="960" cy="540" r="420" fill="none" stroke="#00E5FF" stroke-width="1.5" stroke-dasharray="16,8" opacity="0.25"/>
    <circle cx="960" cy="540" r="380" fill="none" stroke="#D4AF37" stroke-width="1" opacity="0.2"/>

    <!-- Header Banner -->
    <g transform="translate(960, 110)">
      <path d="M -100,-8 C -180,-25 -260,-8 -320,18 C -280,26 -220,20 -160,10 Z" fill="url(#goldTrim)"/>
      <path d="M 100,-8 C 180,-25 260,-8 320,18 C 280,26 220,20 160,10 Z" fill="url(#goldTrim)"/>
      <rect x="-240" y="-38" width="480" height="76" rx="8" fill="url(#stoneSlab)" stroke="url(#goldTrim)" stroke-width="3" filter="url(#shadow)"/>
      <text x="0" y="12" font-size="38" font-weight="900" fill="url(#goldTrim)" text-anchor="middle" letter-spacing="3">STAGE SELECT</text>
    </g>
    <text x="960" y="180" font-size="16" font-weight="600" fill="#C5A059" text-anchor="middle">?대━?????ㅼ쓬 痢듭씠 媛쒕갑?⑸땲?? ?꾩쟾???섏쟾 痢듭쓣 ?좏깮?섏꽭??</text>

    <!-- Stage Grid Altar Backing -->
    <rect x="340" y="220" width="1240" height="660" rx="16" fill="#0E0B0A" stroke="#2D231E" stroke-width="3" opacity="0.85" filter="url(#shadow)"/>
    <rect x="350" y="230" width="1220" height="640" rx="12" fill="none" stroke="url(#goldTrim)" stroke-width="1" opacity="0.2"/>

    <!-- 4x8 Grid: 32 Stages -->
    <g id="Grid_32_Stages" transform="translate(380, 260)">
"""

# Generate 32 Stage Buttons
# Rows: 4, Cols: 8
# Button size: 122 x 122, Spacing: 24
for i in range(1, 33):
    row = (i - 1) // 8
    col = (i - 1) % 8
    bx = col * (122 + 22)
    by = row * (122 + 24)

    if i <= 4:
        # Cleared Stage: Gold Tablet with Gems
        svg_content += f"""
      <!-- Stage {i} : CLEARED -->
      <g id="Stage_Btn_{i}" transform="translate({bx}, {by})">
        <rect width="122" height="122" rx="10" fill="url(#stoneSlab)" stroke="url(#goldTrim)" stroke-width="3" filter="url(#shadow)"/>
        <rect x="6" y="6" width="110" height="110" rx="6" fill="none" stroke="url(#goldTrim)" stroke-width="1" opacity="0.6"/>
        <!-- 4 Corner Gems -->
        <circle cx="10" cy="10" r="3" fill="#D90429"/>
        <circle cx="112" cy="10" r="3" fill="#D90429"/>
        <circle cx="10" cy="112" r="3" fill="#0077B6"/>
        <circle cx="112" cy="112" r="3" fill="#0077B6"/>
        <!-- Stage Number -->
        <text x="61" y="66" font-size="40" font-weight="900" fill="#FFF2B2" text-anchor="middle" filter="url(#glowGold)">{i}</text>
        <!-- Badge -->
        <rect x="18" y="88" width="86" height="20" rx="4" fill="#2E1C0C" stroke="url(#goldTrim)" stroke-width="1"/>
        <text x="61" y="102" font-size="11" font-weight="800" fill="#FFD000" text-anchor="middle">???대━??/text>
      </g>"""
    elif i == 5:
        # Active Stage: Cyan Runic Obsidian with Pulse Glow
        svg_content += f"""
      <!-- Stage {i} : ACTIVE -->
      <g id="Stage_Btn_{i}" transform="translate({bx}, {by})">
        <rect width="122" height="122" rx="10" fill="url(#activeObsidian)" stroke="url(#cyanBorder)" stroke-width="3.5" filter="url(#glowCyan)"/>
        <rect x="6" y="6" width="110" height="110" rx="6" fill="none" stroke="#00E5FF" stroke-width="1.5" stroke-dasharray="6,4"/>
        <!-- Corner Runes -->
        <text x="12" y="20" font-size="10" fill="#00E5FF">??/text>
        <text x="104" y="20" font-size="10" fill="#00E5FF">??/text>
        <text x="12" y="112" font-size="10" fill="#00E5FF">??/text>
        <text x="104" y="112" font-size="10" fill="#00E5FF">??/text>
        <!-- Stage Number -->
        <text x="61" y="66" font-size="42" font-weight="900" fill="#E0F7FA" text-anchor="middle" filter="url(#glowCyan)">{i}</text>
        <!-- Badge -->
        <rect x="22" y="88" width="78" height="20" rx="4" fill="#003847" stroke="#00E5FF" stroke-width="1"/>
        <text x="61" y="102" font-size="11" font-weight="800" fill="#00E5FF" text-anchor="middle">???꾩쟾</text>
      </g>"""
    else:
        # Locked Stage: Cracked Stone with Iron Chains & Skull Lock
        svg_content += f"""
      <!-- Stage {i} : LOCKED -->
      <g id="Stage_Btn_{i}" transform="translate({bx}, {by})">
        <rect width="122" height="122" rx="10" fill="#151210" stroke="url(#ironTrim)" stroke-width="2"/>
        <!-- Chain X Pattern -->
        <line x1="12" y1="12" x2="110" y2="110" stroke="#3D4048" stroke-width="4" stroke-dasharray="8,6"/>
        <line x1="110" y1="12" x2="12" y2="110" stroke="#2B2D33" stroke-width="4" stroke-dasharray="8,6"/>
        <!-- Center Iron Lock Shield -->
        <rect x="43" y="35" width="36" height="36" rx="6" fill="#202227" stroke="#505560" stroke-width="1.5"/>
        <path d="M 52,35 L 52,27 C 52,20 68,20 68,27 L 68,35" fill="none" stroke="#7A8090" stroke-width="2.5"/>
        <circle cx="61" cy="50" r="3.5" fill="#0B0C0E"/>
        <line x1="61" y1="52" x2="61" y2="60" stroke="#0B0C0E" stroke-width="2"/>
        <!-- Stage Number -->
        <text x="61" y="86" font-size="20" font-weight="800" fill="#757780" text-anchor="middle">{i}</text>
        <!-- Badge -->
        <text x="61" y="106" font-size="10" font-weight="600" fill="#555860" text-anchor="middle">?좉?</text>
      </g>"""

svg_content += """
    </g>

    <!-- Footer Controls -->
    <!-- Back to Title -->
    <g transform="translate(380, 930)">
      <rect width="180" height="46" rx="6" fill="url(#stoneSlab)" stroke="url(#goldTrim)" stroke-width="1.5" filter="url(#shadow)"/>
      <text x="90" y="29" font-size="16" font-weight="700" fill="#EAE0D5" text-anchor="middle">????댄?濡?/text>
    </g>

    <!-- Progress Bar -->
    <g transform="translate(1220, 930)">
      <text x="360" y="16" font-size="15" font-weight="700" fill="#D4AF37" text-anchor="end">?섏쟾 ?쒗뙣 吏꾪뻾?? 4/32 (13%)</text>
      <rect y="26" width="360" height="14" rx="7" fill="#14110E" stroke="#332822" stroke-width="1.5"/>
      <rect x="2" y="28" width="46" height="10" rx="5" fill="url(#goldTrim)"/>
    </g>
  </g>

  <!-- ========================================================================= -->
  <!-- FRAME 3: ?뱀꽦 移대뱶 ???쒗뵆由?(1800 x 1080)                                -->
  <!-- ========================================================================= -->
  <g id="3_Dungeon_Cards_Deck" transform="translate(3920, 0)">
    <!-- Canvas BG -->
    <rect width="1800" height="1080" fill="url(#bgDungeon)"/>
    <text x="900" y="80" font-size="34" font-weight="900" fill="url(#goldTrim)" text-anchor="middle" letter-spacing="2">DUNGEON TRAIT CARDS</text>
    <text x="900" y="115" font-size="16" font-weight="600" fill="#C5A059" text-anchor="middle">?멸쾶???μ갑 諛?諛쒗뙋 遺?ъ슜 怨좊뵓 ?먰?吏 移대뱶 ?쒖뒪??/text>

    <!-- 4 Cards Showcase -->
    <!-- Card 1: Flame Dash (Epic) -->
    <g id="Card_Flame_Dash" transform="translate(120, 160)">
      <rect width="360" height="520" rx="16" fill="url(#stoneSlab)" stroke="url(#goldTrim)" stroke-width="4" filter="url(#shadow)"/>
      <!-- Inner Gold Trim -->
      <rect x="12" y="12" width="336" height="496" rx="12" fill="none" stroke="url(#goldTrim)" stroke-width="1.5" opacity="0.7"/>
      <!-- Header Banner Plate -->
      <rect x="24" y="24" width="312" height="48" rx="8" fill="#1A0E0A" stroke="url(#goldTrim)" stroke-width="2"/>
      <text x="180" y="55" font-size="20" font-weight="900" fill="#FFF2B2" text-anchor="middle">?뵦 ?붿뿼 ?뚯쭊</text>
      <!-- Art Window -->
      <rect x="28" y="84" width="304" height="200" rx="8" fill="#2E0E05" stroke="url(#goldTrim)" stroke-width="2"/>
      <circle cx="180" cy="184" r="64" fill="url(#torchGlow)"/>
      <path d="M 180,130 C 200,160 230,180 210,220 C 195,245 165,245 150,220 C 130,190 160,170 180,130 Z" fill="#FF7700" filter="url(#glowGold)"/>
      <!-- Description Parchment -->
      <rect x="28" y="296" width="304" height="150" rx="8" fill="#1C1814" stroke="#3D3025" stroke-width="1.5"/>
      <text x="180" y="330" font-size="15" font-weight="700" fill="#FFB703" text-anchor="middle">?먰봽 ???꾨갑?쇰줈 珥덇퀬???뚯쭊</text>
      <text x="44" y="365" font-size="13" fill="#D4AF37">??荑⑦??? 1.5珥?/text>
      <text x="44" y="390" font-size="13" fill="#D4AF37">??沅ㅼ쟻 ?붿뿼 ?ν뙋 ?앹꽦</text>
      <text x="44" y="415" font-size="13" fill="#D4AF37">???⑥젙 ?뚰뵾 臾댁쟻 0.3珥?/text>
      <!-- Bottom Badge: Cost / Mana -->
      <circle cx="48" cy="482" r="22" fill="#780000" stroke="url(#goldTrim)" stroke-width="2.5" filter="url(#glowGold)"/>
      <text x="48" y="489" font-size="18" font-weight="900" fill="#FFF" text-anchor="middle">EPIC</text>
    </g>

    <!-- Card 2: Runic Shield (Rare) -->
    <g id="Card_Runic_Shield" transform="translate(520, 160)">
      <rect width="360" height="520" rx="16" fill="url(#stoneSlab)" stroke="url(#cyanBorder)" stroke-width="4" filter="url(#shadow)"/>
      <rect x="12" y="12" width="336" height="496" rx="12" fill="none" stroke="#00E5FF" stroke-width="1.5" opacity="0.6"/>
      <rect x="24" y="24" width="312" height="48" rx="8" fill="#071924" stroke="url(#cyanBorder)" stroke-width="2"/>
      <text x="180" y="55" font-size="20" font-weight="900" fill="#E0F7FA" text-anchor="middle">?썳截?猷ъ쓽 諛⑺뙣</text>
      <!-- Art Window -->
      <rect x="28" y="84" width="304" height="200" rx="8" fill="#06121C" stroke="url(#cyanBorder)" stroke-width="2"/>
      <circle cx="180" cy="184" r="64" fill="url(#cyanRuneGlow)"/>
      <path d="M 180,140 L 225,160 L 225,210 C 225,235 180,250 180,250 C 180,250 135,235 135,210 L 135,160 Z" fill="none" stroke="#00E5FF" stroke-width="4" filter="url(#glowCyan)"/>
      <!-- Description -->
      <rect x="28" y="296" width="304" height="150" rx="8" fill="#14191F" stroke="#223344" stroke-width="1.5"/>
      <text x="180" y="330" font-size="15" font-weight="700" fill="#00E5FF" text-anchor="middle">?숉븯 ?쇳빐 諛??쇨꺽 1??臾댄슚??/text>
      <text x="44" y="365" font-size="13" fill="#A5F8FF">???대뱶 ?앹꽦: ?곸떆 ?좎?</text>
      <text x="44" y="390" font-size="13" fill="#A5F8FF">???뚭눼 ??二쇰? ?됰갚 異⑷꺽??/text>
      <text x="44" y="415" font-size="13" fill="#A5F8FF">???ъ깮??荑⑦??? 8.0珥?/text>
      <circle cx="48" cy="482" r="22" fill="#003847" stroke="url(#cyanBorder)" stroke-width="2.5" filter="url(#glowCyan)"/>
      <text x="48" y="489" font-size="17" font-weight="900" fill="#FFF" text-anchor="middle">RARE</text>
    </g>

    <!-- Card 3: Abyssal Leap (Legendary) -->
    <g id="Card_Abyssal_Leap" transform="translate(920, 160)">
      <rect width="360" height="520" rx="16" fill="url(#stoneSlab)" stroke="url(#goldTrim)" stroke-width="5" filter="url(#shadow)"/>
      <rect x="12" y="12" width="336" height="496" rx="12" fill="none" stroke="url(#goldTrim)" stroke-width="2"/>
      <rect x="24" y="24" width="312" height="48" rx="8" fill="#1E0A24" stroke="url(#goldTrim)" stroke-width="2"/>
      <text x="180" y="55" font-size="20" font-weight="900" fill="#FFE57F" text-anchor="middle">???ъ뿰??3???꾩빟</text>
      <!-- Art Window -->
      <rect x="28" y="84" width="304" height="200" rx="8" fill="#15061C" stroke="url(#goldTrim)" stroke-width="2"/>
      <circle cx="180" cy="184" r="64" fill="#9D4EDD" opacity="0.3"/>
      <!-- Wing Icon -->
      <path d="M 180,220 C 230,160 260,180 240,140 C 220,170 190,190 180,220 Z" fill="url(#goldTrim)"/>
      <path d="M 180,220 C 130,160 100,180 120,140 C 140,170 170,190 180,220 Z" fill="url(#goldTrim)"/>
      <!-- Description -->
      <rect x="28" y="296" width="304" height="150" rx="8" fill="#1A121F" stroke="#3A2244" stroke-width="1.5"/>
      <text x="180" y="330" font-size="15" font-weight="700" fill="#E0AAFF" text-anchor="middle">怨듭쨷?먯꽌 理쒕? 2??異붽? ?먰봽</text>
      <text x="44" y="365" font-size="13" fill="#D4AF37">???먰봽 ?믪씠 +35% 利앷?</text>
      <text x="44" y="390" font-size="13" fill="#D4AF37">??怨듭쨷 泥닿났 ?쒓컙 利앷?</text>
      <text x="44" y="415" font-size="13" fill="#D4AF37">??李⑹? ??異⑷꺽??諛⑹텧</text>
      <circle cx="48" cy="482" r="22" fill="#5A189A" stroke="url(#goldTrim)" stroke-width="2.5" filter="url(#glowGold)"/>
      <text x="48" y="488" font-size="14" font-weight="900" fill="#FFD700" text-anchor="middle">LEGEND</text>
    </g>

    <!-- Card 4: Toxic Spikes (Common) -->
    <g id="Card_Toxic_Spikes" transform="translate(1320, 160)">
      <rect width="360" height="520" rx="16" fill="url(#stoneSlab)" stroke="url(#ironTrim)" stroke-width="3" filter="url(#shadow)"/>
      <rect x="12" y="12" width="336" height="496" rx="12" fill="none" stroke="#505560" stroke-width="1.5" opacity="0.6"/>
      <rect x="24" y="24" width="312" height="48" rx="8" fill="#0C140F" stroke="#3D5042" stroke-width="1.5"/>
      <text x="180" y="55" font-size="20" font-weight="900" fill="#C8E6C9" text-anchor="middle">?좑툘 ?낆꽦 媛??/text>
      <!-- Art Window -->
      <rect x="28" y="84" width="304" height="200" rx="8" fill="#0A120D" stroke="#3D5042" stroke-width="1.5"/>
      <circle cx="180" cy="184" r="50" fill="#2D6A4F" opacity="0.3"/>
      <path d="M 180,140 L 195,190 L 220,170 L 195,200 L 230,220 L 180,210 L 130,220 L 165,200 L 140,170 L 165,190 Z" fill="#52B788"/>
      <!-- Description -->
      <rect x="28" y="296" width="304" height="150" rx="8" fill="#121A14" stroke="#253528" stroke-width="1.5"/>
      <text x="180" y="330" font-size="15" font-weight="700" fill="#74C69D" text-anchor="middle">諛쒗뙋???낆꽦 媛???몃옪 ?ㅼ튂</text>
      <text x="44" y="365" font-size="13" fill="#A3B18A">??紐ъ뒪??吏??以묐룆 ?쇳빐</text>
      <text x="44" y="390" font-size="13" fill="#A3B18A">???대룞 ?띾룄 20% 媛먯냽</text>
      <text x="44" y="415" font-size="13" fill="#A3B18A">??吏???쒓컙: 10.0珥?/text>
      <circle cx="48" cy="482" r="22" fill="#1B4332" stroke="#52B788" stroke-width="2"/>
      <text x="48" y="489" font-size="15" font-weight="900" fill="#FFF" text-anchor="middle">NORM</text>
    </g>
  </g>
</svg>
"""

# Save to Desktop and Project
desktop_path = r"C:\Users\hui33\OneDrive\Desktop\Dungeon_UI_Master_Design.svg"
project_path = r"c:\UnityProjects\2026_TraitFall_Leegangmin\Dungeon_UI_Master_Design.svg"

with open(desktop_path, "w", encoding="utf-8") as f:
    f.write(svg_content)

with open(project_path, "w", encoding="utf-8") as f:
    f.write(svg_content)

print(f"Generated SVG on Desktop: {desktop_path}")
print(f"Generated SVG in Project: {project_path}")

