// Each row follows the locale order below. The simplified Chinese source text doubles as the key.
(() => {
  "use strict";
  const locales=["zh-CN","zh-TW","en","ja","ko","de","fr","es"];
  const rows=`
语言|語言|Language|言語|언어|Sprache|Langue|Idioma
本机不支持 10 位 4:2:2，已自动选择 GPU 4:2:0|本機不支援 10 位元 4:2:2，已自動選擇 GPU 4:2:0|10-bit 4:2:2 unavailable. GPU 4:2:0 selected automatically.|10 ビット 4:2:2 非対応のため、GPU 4:2:0 を自動選択しました|10비트 4:2:2를 지원하지 않아 GPU 4:2:0을 자동으로 선택했습니다|10-Bit 4:2:2 nicht verfügbar. GPU 4:2:0 automatisch gewählt.|4:2:2 10 bits indisponible. GPU 4:2:0 sélectionné automatiquement.|4:2:2 de 10 bits no disponible. Se seleccionó GPU 4:2:0 automáticamente.
外观|外觀|Appearance|外観|화면 모드|Darstellung|Apparence|Apariencia
跟随系统|跟隨系統|System|システム|시스템|System|Système|Sistema
浅色|淺色|Light|ライト|라이트|Hell|Clair|Claro
深色|深色|Dark|ダーク|다크|Dunkel|Sombre|Oscuro
使用说明|使用說明|Help|ヘルプ|도움말|Hilfe|Aide|Ayuda
仅在本机处理|僅在本機處理|Processed locally|端末内のみで処理|로컬에서만 처리|Nur auf diesem Gerät|Traitement local|Procesamiento local
照片工作区|相片工作區|Photo workspace|写真ワークスペース|사진 작업 공간|Arbeitsbereich|Espace photo|Área de fotos
拖入 HDR PQ 照片|拖入 HDR PQ 相片|Drop HDR PQ photos here|HDR PQ 写真をドロップ|HDR PQ 사진을 여기에 놓으세요|HDR-PQ-Fotos hier ablegen|Déposez vos photos HDR PQ ici|Arrastra aquí tus fotos HDR PQ
单张预览效果，多张自动批量转换|單張預覽效果，多張自動批次轉換|Preview one photo or batch convert several|1 枚でプレビュー、複数枚で一括変換|한 장은 미리 보기, 여러 장은 일괄 변환|Ein Foto für die Vorschau oder mehrere für die Stapelverarbeitung|Une photo pour l’aperçu ou plusieurs pour la conversion par lot|Una foto para la vista previa o varias para la conversión por lotes
选择照片|選擇相片|Select photos|写真を選択|사진 선택|Fotos auswählen|Choisir des photos|Elegir fotos
选择文件夹|選擇資料夾|Select folder|フォルダーを選択|폴더 선택|Ordner auswählen|Choisir un dossier|Elegir carpeta
请启动 HIF Assist for Canon.exe，在本机使用 Windows HEVC 组件。|請啟動 HIF Assist for Canon.exe，以使用本機 Windows HEVC 元件。|Open HIF Assist for Canon.exe to use the Windows HEVC components on this device.|Windows の HEVC 機能を使用するには HIF Assist for Canon.exe を起動してください。|Windows HEVC 구성 요소를 사용하려면 HIF Assist for Canon.exe를 실행하세요.|Starten Sie HIF Assist for Canon.exe, um die Windows-HEVC-Komponenten zu nutzen.|Ouvrez HIF Assist for Canon.exe pour utiliser les composants HEVC de Windows.|Abre HIF Assist for Canon.exe para usar los componentes HEVC de Windows.
换一组照片|換一組相片|Replace photos|写真を入れ替える|사진 교체|Fotos ersetzen|Remplacer les photos|Cambiar fotos
清空|清除|Clear|クリア|지우기|Leeren|Effacer|Vaciar
拖动分隔线|拖曳分隔線|Drag the divider|境界線をドラッグ|구분선 드래그|Trennlinie verschieben|Faire glisser la séparation|Arrastrar el divisor
全屏查看|全螢幕檢視|Full screen|全画面表示|전체 화면|Vollbild|Plein écran|Pantalla completa
原始 PQ|原始 PQ|Original PQ|元の PQ|원본 PQ|Original-PQ|PQ d’origine|PQ original
对比|比較|Compare|比較|비교|Vergleich|Comparer|Comparar
转换前|轉換前|Before|変換前|변환 전|Vorher|Avant|Antes
转换后|轉換後|After|変換後|변환 후|Nachher|Après|Después
左侧|左側|Left|左|왼쪽|Links|Gauche|Izquierda
右侧|右側|Right|右|오른쪽|Rechts|Droite|Derecha
文件名|檔案名稱|Filename|ファイル名|파일 이름|Dateiname|Nom du fichier|Nombre de archivo
曲线|曲線|Curve|カーブ|곡선|Kurve|Courbe|Curva
状态|狀態|Status|状態|상태|Status|État|Estado
松开以导入照片|放開以匯入相片|Drop to import|ドロップして読み込む|놓아서 가져오기|Zum Importieren loslassen|Relâcher pour importer|Suelta para importar
转换设置|轉換設定|Conversion settings|変換設定|변환 설정|Konvertierung|Conversion|Conversión
重置|重設|Reset|リセット|초기화|Zurücksetzen|Réinitialiser|Restablecer
按机型|依機型|By camera|機種別|카메라별|Kamera|Par appareil|Por cámara
手动|手動|Manual|手動|수동|Manuell|Manuel|Manual
佳能机型|Canon 機型|Canon camera|キヤノンの機種|캐논 모델|Canon-Modell|Modèle Canon|Modelo Canon
自动曲线|自動曲線|Auto curve|自動カーブ|자동 곡선|Automatische Kurve|Courbe auto|Curva automática
色彩转换|色彩轉換|Color transform|色変換|색상 변환|Farbtransformation|Transformation de couleur|Transformación de color
佳能查看帮助|Canon 檢視輔助|Canon view assist|キヤノン ビューアシスト|캐논 보기 지원|Canon-Anzeigehilfe|Aide à l’affichage Canon|Ayuda de visualización Canon
Windows 系统预览|Windows 系統預覽|Windows preview|Windows プレビュー|Windows 미리 보기|Windows-Vorschau|Aperçu Windows|Vista previa de Windows
Windows · 资源管理器|Windows · 檔案總管|Windows · Explorer|Windows · エクスプローラー|Windows · 탐색기|Windows · Explorer|Windows · Explorateur|Windows · Explorador
峰值码值|峰值碼值|Peak code value|ピークコード値|피크 코드값|Spitzencodewert|Valeur de crête|Valor de pico
色调曲线|色調曲線|Tone curve|トーンカーブ|톤 곡선|Tonwertkurve|Courbe tonale|Curva tonal
中性灰阶输入和输出的 10 位码值|中性灰階輸入和輸出的 10 位元碼值|10-bit neutral gray input and output|無彩色の 10 ビット入出力値|무채색 10비트 입출력 값|10-Bit-Ein- und Ausgangswerte für neutrales Grau|Valeurs d’entrée et de sortie du gris neutre sur 10 bits|Valores de entrada y salida del gris neutro de 10 bits
输出设置|輸出設定|Output|出力設定|출력 설정|Ausgabe|Sortie|Salida
色度采样|色度取樣|Chroma sampling|クロマサンプリング|크로마 샘플링|Farbabtastung|Échantillonnage|Muestreo de color
编码器|編碼器|Encoder|エンコーダー|인코더|Encoder|Encodeur|Codificador
编码质量|編碼品質|Encoding quality|エンコード品質|인코딩 품질|Kodierqualität|Qualité d’encodage|Calidad
并行度|平行度|Parallelism|並列数|병렬 처리 수|Parallelität|Parallélisme|Paralelismo
自动并行度显示两个数，依次为解码与颜色转换的线程上限、编码的线程上限。|自動平行度顯示兩個數字，依序為解碼與色彩轉換的執行緒上限、編碼的執行緒上限。|Auto parallelism shows two thread limits. The first applies to decoding and color conversion, the second to encoding.|並列数が自動の場合、スレッド数の上限を 2 つ表示します。左はデコードと色変換、右はエンコードです。|자동 병렬 처리의 두 숫자는 각각 디코딩 및 색상 변환과 인코딩에 쓰이는 최대 스레드 수입니다.|Die automatische Parallelität zeigt zwei Obergrenzen für Threads an. Die erste gilt für Dekodierung und Farbumwandlung, die zweite für Kodierung.|En mode auto, le parallélisme indique deux limites de threads. La première concerne le décodage et la conversion des couleurs, la seconde l’encodage.|El paralelismo automático indica dos límites de hilos. El primero corresponde a la decodificación y la conversión de color, el segundo a la codificación.
紧凑|精簡|Compact|コンパクト|작은 파일|Kompakt|Compact|Compacto
标准|標準|Standard|標準|표준|Standard|Standard|Estándar
高质量|高品質|High quality|高画質|고품질|Hohe Qualität|Haute qualité|Alta calidad
自动 · {0}|自動 · {0}|Auto · {0}|自動 · {0}|자동 · {0}|Auto · {0}|Auto · {0}|Auto · {0}
正在测试编码速度…|正在測試編碼速度…|Testing encoder speed…|エンコード速度を測定中…|인코딩 속도 측정 중…|Kodiergeschwindigkeit wird getestet…|Test de la vitesse d’encodage…|Probando la velocidad de codificación…
{0} · {1} 线程|{0} · {1} 執行緒|{0} · {1} threads|{0} · {1} スレッド|{0} · 스레드 {1}개|{0} · {1} Threads|{0} · {1} threads|{0} · {1} hilos
编码器不可用|編碼器無法使用|Encoder unavailable|エンコーダーを利用できません|인코더를 사용할 수 없습니다|Encoder nicht verfügbar|Encodeur indisponible|Codificador no disponible
自动模式在本机试编码，选择速度最快的可用编码器。若不支持 10 位 4:2:2 且 GPU 支持 4:2:0，会自动改用 GPU 4:2:0。|自動模式在本機試編碼，選擇速度最快的可用編碼器。若不支援 10 位元 4:2:2 且 GPU 支援 4:2:0，會自動改用 GPU 4:2:0。|Auto runs a local encoding test and selects the fastest compatible encoder. If 10-bit 4:2:2 is unavailable, GPU 4:2:0 is selected when supported.|自動モードではこの端末で試しにエンコードし、対応する最速のエンコーダーを選択します。10 ビット 4:2:2 が使えず、GPU が 4:2:0 に対応している場合は GPU 4:2:0 に切り替えます。|자동 모드는 이 기기에서 시험 인코딩을 거쳐 가장 빠른 호환 인코더를 선택합니다. 10비트 4:2:2를 지원하지 않고 GPU가 4:2:0을 지원하면 GPU 4:2:0으로 전환합니다.|Im Automatikmodus wird lokal die Geschwindigkeit der kompatiblen Encoder getestet und der schnellste ausgewählt. Wenn 10-Bit 4:2:2 fehlt, wird auf GPU 4:2:0 umgestellt, sofern verfügbar.|Le mode auto teste l’encodage sur cet appareil et choisit l’encodeur compatible le plus rapide. Si le 4:2:2 10 bits est indisponible, il passe au 4:2:0 sur GPU quand celui-ci le permet.|El modo automático prueba la codificación local y elige el codificador compatible más rápido. Si no se admite 4:2:2 de 10 bits, se usa 4:2:0 en la GPU cuando está disponible.
编码质量和色度采样可独立设置。并行度限制同时处理图块的线程数。|編碼品質和色度取樣可獨立設定。平行度限制同時處理圖塊的執行緒數。|Set encoding quality independently of chroma sampling. Parallelism limits the number of threads processing tiles at once.|エンコード品質とクロマサンプリングは個別に設定できます。並列数はタイルを同時に処理するスレッド数の上限です。|인코딩 품질과 크로마 샘플링은 별도로 설정할 수 있습니다. 병렬 처리 수는 타일을 동시에 처리하는 스레드 수의 상한입니다.|Kodierqualität und Farbabtastung lassen sich unabhängig einstellen. Die Parallelität begrenzt die Anzahl der Threads, die gleichzeitig Kacheln verarbeiten.|La qualité d’encodage et l’échantillonnage des couleurs se règlent séparément. Le parallélisme limite le nombre de threads qui traitent les tuiles simultanément.|Ajusta la calidad de codificación y el muestreo de color por separado. El paralelismo limita el número de hilos que procesan bloques a la vez.
自动|自動|Auto|自動|자동|Automatisch|Auto|Automático
输出位置|輸出位置|Save to|保存先|저장 위치|Speicherort|Destination|Destino
源文件夹|來源資料夾|Source folder|元のフォルダー|원본 폴더|Quellordner|Dossier source|Carpeta de origen
指定文件夹|指定資料夾|Custom folder|指定フォルダー|지정 폴더|Zielordner|Autre dossier|Otra carpeta
文件名模板|檔名範本|Filename template|ファイル名の書式|파일 이름 서식|Dateinamenvorlage|Modèle de nom|Plantilla de nombre
插入参数|插入參數|Insert field|項目を挿入|필드 삽입|Feld einfügen|Insérer un champ|Insertar campo
原文件名|原始檔名|Original name|元のファイル名|원본 이름|Originalname|Nom d’origine|Nombre original
序号|序號|Sequence number|連番|일련 번호|Laufende Nummer|Numéro de série|Número de secuencia
导出 HEIF|匯出 HEIF|Export HEIF|HEIF を書き出す|HEIF 내보내기|HEIF exportieren|Exporter en HEIF|Exportar HEIF
保留原始尺寸，原片不会被修改|保留原始尺寸，原始檔案不會被修改|Original size retained. Source files stay untouched.|元の解像度を維持し、原本は変更しません|원본 크기를 유지하며 원본 파일은 변경되지 않습니다|Originalgröße und Quelldateien bleiben erhalten.|Taille et fichiers d’origine préservés.|Se conservan el tamaño y los originales.
关闭|關閉|Close|閉じる|닫기|Schließen|Fermer|Cerrar
系统要求|系統需求|System requirements|動作環境|시스템 요구 사항|Systemanforderungen|Configuration requise|Requisitos del sistema
机型与曲线|機型與曲線|Cameras and curves|機種とカーブ|카메라와 곡선|Kameras und Kurven|Appareils et courbes|Cámaras y curvas
Windows 模式直接调用系统。Direct2D 使用系统 HDR 色调映射，资源管理器使用 8 位缩略图颜色。导出为 10 位也不会增加缩略图的色彩精度。|Windows 模式直接呼叫系統。Direct2D 使用系統 HDR 色調映射，檔案總管使用 8 位元縮圖色彩。匯出為 10 位元也不會增加縮圖的色彩精度。|Windows modes call the system directly. Direct2D applies Windows HDR tone mapping. Explorer provides 8-bit thumbnail colors. A 10-bit export preserves their original precision.|Windows モードはシステムを直接使用します。Direct2D は Windows の HDR トーンマッピング、エクスプローラーは 8 ビットのサムネイル色を使います。10 ビットで出力しても元の色精度は変わりません。|Windows 모드는 시스템을 직접 호출합니다. Direct2D는 시스템 HDR 톤 매핑을 사용하며 탐색기는 8비트 축소판 색상을 제공합니다. 10비트로 내보내도 원본의 색 정밀도는 높아지지 않습니다.|Die Windows-Modi nutzen direkt das System. Direct2D nutzt die HDR-Tonwertzuordnung von Windows. Explorer liefert 8-Bit-Vorschaubilder. Der Export mit 10 Bit erhöht deren Farbtiefe nicht.|Les modes Windows utilisent directement le système. Direct2D applique le mappage tonal HDR de Windows. L’Explorateur fournit des couleurs 8 bits. L’export 10 bits ne peut pas en accroître la précision.|Los modos de Windows usan el sistema directamente. Direct2D aplica el mapeo tonal HDR de Windows. El Explorador proporciona colores de miniatura de 8 bits. Exportar a 10 bits no mejora su precisión.
批量转换与导出|批次轉換與匯出|Batch conversion and export|一括変換と書き出し|일괄 변환 및 내보내기|Stapelverarbeitung und Export|Conversion par lot et export|Conversión por lotes y exportación
照片仅在本机处理。转换需要 Windows 上可用的 HEVC 组件。可选的采样格式与硬件加速取决于本机编码器。|相片僅在本機處理。轉換需要可用的 Windows HEVC 元件。可選的取樣格式與硬體加速取決於本機編碼器。|Photos stay on this device. Conversion requires working Windows HEVC components. Available sampling formats and hardware acceleration depend on your encoders.|写真はこのデバイス内で処理します。変換には Windows の HEVC 機能が必要です。選択可能な形式やハードウェアの利用可否はエンコーダーによって異なります。|사진은 이 장치에서만 처리합니다. 변환하려면 Windows HEVC 구성 요소가 필요합니다. 지원하는 샘플링 형식과 하드웨어 가속은 인코더에 따라 다릅니다.|Fotos bleiben auf diesem Gerät. Für die Konvertierung sind Windows-HEVC-Komponenten erforderlich. Abtastformate und Hardwarebeschleunigung hängen vom Encoder ab.|Les photos restent sur cet appareil. Les composants HEVC de Windows sont nécessaires. L’échantillonnage et l’accélération matérielle dépendent des encodeurs installés.|Las fotos permanecen en este dispositivo. Se necesitan los componentes HEVC de Windows. El muestreo y la aceleración por hardware dependen de los codificadores disponibles.
导入 10 位 BT.2020 HDR PQ 照片。默认机型为 EOS R5 Mark II。自动模式逐张读取峰值，缺失时采用 721。手动模式可直接指定曲线。|匯入 10 位元 BT.2020 HDR PQ 相片。預設機型為 EOS R5 Mark II。自動模式逐張讀取峰值，缺失時採用 721。手動模式可直接指定曲線。|Import 10-bit BT.2020 HDR PQ photos. The default camera is EOS R5 Mark II. Auto mode reads each photo’s peak value and uses 721 if absent. Manual mode lets you choose the curve.|10 ビット BT.2020 HDR PQ 写真を読み込みます。既定の機種は EOS R5 Mark II です。自動モードでは写真ごとにピーク値を取得し、取得できなければ 721 を使います。手動ではカーブを選択できます。|10비트 BT.2020 HDR PQ 사진을 가져오세요. 기본 카메라는 EOS R5 Mark II입니다. 자동 모드는 각 사진의 피크값을 읽으며 없으면 721을 사용합니다. 수동 모드에서는 곡선을 직접 선택합니다.|Importieren Sie 10-Bit-Fotos in BT.2020 HDR PQ. Voreingestellt ist die EOS R5 Mark II. Im Automatikmodus wird der Spitzenwert jedes Fotos gelesen, ersatzweise 721. Im manuellen Modus wählen Sie die Kurve selbst.|Importez des photos HDR PQ BT.2020 10 bits. L’appareil par défaut est l’EOS R5 Mark II. Le mode auto lit la crête de chaque photo ou utilise 721 en son absence. En mode manuel, choisissez la courbe.|Importa fotos HDR PQ BT.2020 de 10 bits. La cámara predeterminada es la EOS R5 Mark II. El modo automático lee el pico de cada foto y usa 721 si falta. El modo manual permite elegir la curva.
在对比视图中独立选择左右曲线，拖动分隔线查看差异。对比选择不影响导出。原始 PQ 展示未经色调映射的码值。|在比較檢視中獨立選擇左右曲線，拖曳分隔線檢視差異。比較選擇不影響匯出。原始 PQ 顯示未經色調映射的碼值。|Compare two curves by choosing each side and dragging the divider. This does not change the export. Original PQ shows code values before tone mapping.|比較では左右のカーブを別々に選び、境界線をドラッグします。書き出しには影響しません。元の PQ はトーンマッピング前の値です。|비교 화면에서 양쪽 곡선을 따로 선택하고 구분선을 드래그하세요. 내보내기 설정은 바뀌지 않습니다. 원본 PQ는 톤 매핑 전 코드값을 표시합니다.|Wählen Sie für den Vergleich links und rechts eine Kurve aus und ziehen Sie die Trennlinie. Der Export bleibt unverändert. Original-PQ zeigt die Werte vor der Tonwertzuordnung.|Choisissez une courbe de chaque côté et faites glisser la séparation. La comparaison ne modifie pas l’export. Le PQ d’origine montre les valeurs avant mappage tonal.|Elige una curva por lado y arrastra el divisor para comparar. Esto no afecta a la exportación. El PQ original muestra los valores previos al mapeo tonal.
导入多张照片时自动进入批量模式。可保存到各自的源文件夹，也可统一导出到指定文件夹。点击文件名旁的加号插入参数。|匯入多張相片時自動進入批次模式。可儲存到各自的來源資料夾，也可統一匯出到指定資料夾。按檔名旁的加號插入參數。|Select several photos to start a batch. Export beside each source file or to one folder. Use the plus sign next to the filename to insert fields.|複数の写真を選ぶと一括処理が始まります。各原本と同じ場所、または指定したフォルダーに書き出します。ファイル名の横の ＋ で項目を挿入できます。|여러 사진을 가져오면 일괄 처리합니다. 각각 원본 폴더에 저장하거나 지정 폴더에 함께 저장할 수 있습니다. 파일 이름 옆의 더하기 기호로 필드를 삽입하세요.|Wählen Sie mehrere Fotos für die Stapelverarbeitung. Speichern Sie neben dem jeweiligen Original oder in einem gemeinsamen Zielordner. Über das Pluszeichen fügen Sie Felder in den Dateinamen ein.|Importez plusieurs photos pour les traiter par lot. Exportez dans les dossiers d’origine ou dans un seul dossier. Le signe plus près du nom permet d’insérer des champs.|Selecciona varias fotos para procesarlas por lotes. Guarda cada una junto al original o todas en la carpeta elegida. Usa el signo más para insertar campos en el nombre.
正在检测本机 HEVC…|正在偵測本機 HEVC…|Checking local HEVC…|HEVC を確認中…|HEVC 확인 중…|HEVC wird geprüft…|Vérification HEVC…|Comprobando HEVC…
请使用 HIF Assist for Canon.exe 打开以访问本机 HEVC|請使用 HIF Assist for Canon.exe 開啟以存取本機 HEVC|Open HIF Assist for Canon.exe to use local HEVC|HIF Assist for Canon.exe から起動して HEVC を使用してください|로컬 HEVC를 사용하려면 HIF Assist for Canon.exe를 실행하세요|HIF Assist for Canon.exe für lokales HEVC starten|Ouvrez HIF Assist for Canon.exe pour utiliser HEVC|Abre HIF Assist for Canon.exe para usar HEVC local
本机 HEVC 扩展不可用，无法确认授权或调用解码器|本機 HEVC 擴充功能無法使用，無法確認授權或呼叫解碼器|HEVC extension unavailable. License or decoder check failed.|HEVC 拡張機能が使用できません。ライセンスまたはデコーダーの確認に失敗しました。|HEVC 확장을 사용할 수 없습니다. 라이선스 또는 디코더 확인에 실패했습니다.|HEVC-Erweiterung fehlt oder Lizenz- bzw. Decoderprüfung fehlgeschlagen.|Extension HEVC indisponible. Échec de la vérification de la licence ou du décodeur.|Extensión HEVC no disponible. No se pudo verificar la licencia o el decodificador.
没有可用的 10 位 HEVC 编码器|無可用的 10 位元 HEVC 編碼器|No 10-bit HEVC encoder available|10 ビット HEVC エンコーダーがありません|10비트 HEVC 인코더를 사용할 수 없습니다|Kein 10-Bit-HEVC-Encoder verfügbar|Aucun encodeur HEVC 10 bits disponible|No hay un codificador HEVC de 10 bits
{0} 不支持 10 位 {1}|{0} 不支援 10 位元 {1}|{0} does not support 10-bit {1}|{0} は 10 ビット {1} に非対応です|{0}에서 10비트 {1}을 지원하지 않습니다|{0} unterstützt kein 10-Bit-{1}|{0} ne prend pas en charge {1} 10 bits|{0} no admite {1} de 10 bits
可手动选择 {0}|可手動選擇 {0}|Select {0} manually|{0} を手動で選択できます|{0} 직접 선택 가능|{0} manuell wählen|Sélectionnez {0} manuellement|Selecciona {0} manualmente
本机 HEVC · {0} · {1} 线程|本機 HEVC · {0} · {1} 執行緒|Local HEVC · {0} · {1} threads|ローカル HEVC · {0} · {1} スレッド|로컬 HEVC · {0} · 스레드 {1}개|Lokales HEVC · {0} · {1} Threads|HEVC local · {0} · {1} threads|HEVC local · {0} · {1} hilos
系统接口不可用|系統介面無法使用|System API unavailable|システム API が利用できません|시스템 API 사용 불가|System-API nicht verfügbar|API système indisponible|API del sistema no disponible
当前输出|目前輸出|Current output|現在の出力|현재 출력|Aktuelle Ausgabe|Sortie actuelle|Salida actual
系统未提供灰阶曲线|系統未提供灰階曲線|No grayscale curve from Windows|Windows のグレースケールカーブなし|시스템 회색조 곡선 없음|Keine Graustufenkurve vom System|Courbe de gris non fournie par Windows|Windows no proporciona curva de grises
由系统直接渲染，不使用模拟曲线|由系統直接彩現，不使用模擬曲線|Rendered directly by Windows|Windows が直接レンダリングします|Windows에서 직접 렌더링|Direkt von Windows gerendert|Rendu direct par Windows|Renderizado directo de Windows
资源管理器返回 8 位颜色，导出为 10 位|檔案總管傳回 8 位元色彩，匯出為 10 位元|Explorer returns 8-bit color, exported at 10 bits|エクスプローラーの 8 ビット色を 10 ビットで出力|탐색기의 8비트 색상을 10비트로 내보냅니다|8-Bit-Farben aus Explorer, Export in 10 Bit|Couleurs 8 bits de l’Explorateur exportées en 10 bits|Color de 8 bits del Explorador exportado a 10 bits
从照片读取峰值码值，默认使用 721|從相片讀取峰值碼值，預設使用 721|Peak read from photo. Default 721.|写真のピーク値を使用。既定値 721|사진에서 피크값 읽기, 기본값 721|Spitzenwert aus Foto, Standard 721|Crête lue dans la photo, 721 par défaut|Pico de la foto, 721 por defecto
所有照片使用所选曲线和峰值码值|所有相片使用所選曲線和峰值碼值|Apply this curve and peak to all photos|すべての写真に同じカーブとピーク値を使用|선택한 곡선과 피크값을 모든 사진에 적용|Kurve und Spitzenwert für alle Fotos|Même courbe et crête pour toutes les photos|Misma curva y pico para todas las fotos
自动读取每张照片的峰值码值|自動讀取每張相片的峰值碼值|Read the peak from each photo|写真ごとにピーク値を取得|사진별로 피크값 자동 읽기|Spitzenwert pro Foto ermitteln|Lecture de la crête de chaque photo|Leer el pico de cada foto
未读到支持的峰值码值，使用 721|未讀到支援的峰值碼值，使用 721|No supported peak found. Using 721.|対応ピーク値なし。721 を使用します|지원되는 피크값이 없어 721 사용|Kein gültiger Spitzenwert. 721 wird verwendet.|Crête non valide. Utilisation de 721.|Pico no compatible. Se usa 721.
峰值 769，已切换至 Type 1|峰值 769，已切換至 Type 1|Peak 769 detected. Switched to Type 1.|ピーク値 769 のため Type 1 に切り替え|피크값 769, Type 1로 전환됨|Spitzenwert 769. Wechsel zu Type 1.|Crête 769. Passage à Type 1.|Pico 769. Se usa Type 1.
已读取原片峰值码值 {0}|已讀取原始峰值碼值 {0}|Source peak {0}|原本のピーク値 {0}|원본 피크값 {0}|Spitzenwert des Originals {0}|Crête d’origine {0}|Pico original {0}
逐张读取|逐張讀取|Per photo|写真ごと|사진별|Pro Foto|Par photo|Por foto
随首张照片|依首張相片|First photo’s folder|先頭の写真の場所|첫 사진 폴더|Wie erstes Foto|1re photo|Primera foto
文件名模板无效|檔名範本無效|Invalid filename template|ファイル名の書式が無効です|잘못된 파일 이름 서식|Ungültige Dateinamenvorlage|Modèle de nom non valide|Plantilla no válida
选择输出文件夹|選擇輸出資料夾|Select output folder|保存先を選択|출력 폴더 선택|Zielordner wählen|Choisir la destination|Elegir destino
无法打开目录|無法開啟資料夾|Could not open folder|フォルダーを開けません|폴더를 열 수 없습니다|Ordner kann nicht geöffnet werden|Impossible d’ouvrir le dossier|No se pudo abrir la carpeta
仅支持 HDR PQ 的 HIF、HEIF 或 HEIC 照片|僅支援 HDR PQ 的 HIF、HEIF 或 HEIC 相片|Choose an HDR PQ photo in HIF, HEIF or HEIC format|HDR PQ の HIF、HEIF、HEIC 写真にのみ対応しています|HDR PQ HIF, HEIF 또는 HEIC 사진만 지원합니다|Nur HDR-PQ-Fotos im Format HIF, HEIF oder HEIC|Sélectionnez une photo HDR PQ au format HIF, HEIF ou HEIC|Elige una foto HDR PQ en formato HIF, HEIF o HEIC
已忽略 {0} 个其他格式文件|已略過 {0} 個其他格式檔案|Skipped files in other formats · {0}|別形式のファイル {0} 件をスキップしました|다른 형식의 파일 {0}개 건너뜀|Andere Formate übersprungen · {0}|Fichiers d’autres formats ignorés · {0}|Archivos de otros formatos omitidos · {0}
无法读取文件或文件夹|無法讀取檔案或資料夾|Could not read file or folder|ファイルまたはフォルダーを読み込めません|파일 또는 폴더 읽기 실패|Datei oder Ordner nicht lesbar|Fichier ou dossier illisible|No se pudo leer el archivo o la carpeta
批量转换 · {0} 张|批次轉換 · {0} 張|Batch · {0} photos|一括変換 · {0} 枚|일괄 변환 · {0}장|Stapel · {0} Fotos|Lot · {0} photos|Lote · {0} fotos
正在读取照片…|正在讀取相片…|Reading photo…|写真を読み込み中…|사진 읽는 중…|Foto wird geladen…|Lecture de la photo…|Leyendo foto…
正在生成预览|正在產生預覽|Generating preview|プレビューを作成中|미리 보기 생성 중|Vorschau wird erstellt|Création de l’aperçu|Creando vista previa
解码|解碼|Decoding|デコード中|디코딩 중|Dekodierung|Décodage|Decodificando
颜色转换|色彩轉換|Converting colors|色変換中|색상 변환 중|Farbumwandlung|Conversion des couleurs|Convirtiendo colores
编码|編碼|Encoding|エンコード中|인코딩 중|Kodierung|Encodage|Codificando
正在写入|正在寫入|Writing|書き込み中|쓰는 중|Speichern|Écriture|Guardando
等待|等待|Waiting|待機中|대기 중|Warten|En attente|En espera
已暂停|已暫停|Paused|一時停止中|일시 중지됨|Pausiert|En pause|En pausa
继续|繼續|Resume|再開|계속|Fortsetzen|Reprendre|Reanudar
暂停|暫停|Pause|一時停止|일시 중지|Pause|Pause|Pausar
正在批量转换|正在批次轉換|Converting batch|一括変換中|일괄 변환 중|Stapelverarbeitung|Conversion par lot|Convirtiendo lote
已完成|已完成|Done|完了|완료|Fertig|Terminé|Listo
转换中|轉換中|Converting|変換中|변환 중|Konvertierung|Conversion|Convirtiendo
{0} 张失败|{0} 張失敗|{0} failed|{0} 枚失敗|{0}장 실패|{0} fehlgeschlagen|Échecs · {0}|Fallos · {0}
重新转换|重新轉換|Convert again|再変換|다시 변환|Erneut konvertieren|Reconvertir|Volver a convertir
已导出|已匯出|Exported|書き出し完了|내보냄|Exportiert|Exporté|Exportado
已导出 {0} · {1}|已匯出 {0} · {1}|Exported {0} · {1}|{0} を書き出しました · {1}|{0} 내보냄 · {1}|{0} exportiert · {1}|{0} exporté · {1}|Se exportó {0} · {1}
重新读取|重新讀取|Reload|再読み込み|다시 읽기|Neu laden|Recharger|Recargar
再次导出|再次匯出|Export again|再度書き出す|다시 내보내기|Erneut exportieren|Exporter à nouveau|Volver a exportar
导出|匯出|Export|書き出し|내보내기|Exportieren|Exporter|Exportar
批量导出|批次匯出|Export batch|一括書き出し|일괄 내보내기|Stapel exportieren|Exporter le lot|Exportar lote
继续转换|繼續轉換|Resume conversion|変換を再開|변환 계속|Konvertierung fortsetzen|Reprendre la conversion|Reanudar conversión
写入失败|寫入失敗|Write failed|書き込み失敗|쓰기 실패|Schreibfehler|Échec de l’écriture|Error de escritura
处理失败|處理失敗|Processing failed|処理に失敗しました|처리 실패|Verarbeitung fehlgeschlagen|Échec du traitement|Error de procesamiento
无法读取照片|無法讀取相片|Could not read photo|写真を読み込めません|사진을 읽을 수 없습니다|Foto nicht lesbar|Photo illisible|No se pudo leer la foto
无法使用所选系统接口|無法使用所選系統介面|Selected system API unavailable|選択した API は利用できません|선택한 시스템 API 사용 불가|Gewählte System-API nicht verfügbar|API système sélectionnée indisponible|API del sistema elegida no disponible
照片格式或尺寸不受支持|相片格式或尺寸不支援|Unsupported photo format or dimensions|写真の形式またはサイズが非対応です|지원하지 않는 사진 형식 또는 크기|Format oder Bildgröße nicht unterstützt|Format ou dimensions non pris en charge|Formato o tamaño de foto no compatible
当前浏览器未启用全屏|目前瀏覽器未啟用全螢幕|Full screen unavailable in this browser|ブラウザーで全画面にできません|이 브라우저는 전체 화면을 지원하지 않습니다|Vollbild in diesem Browser nicht verfügbar|Plein écran indisponible dans ce navigateur|Pantalla completa no disponible en este navegador
没有可用的编码器|無可用的編碼器|No encoder available|エンコーダーがありません|사용 가능한 인코더 없음|Kein Encoder verfügbar|Aucun encodeur disponible|No hay codificador disponible
处理中，请稍候|處理中，請稍候|Processing, please wait|処理中です。お待ちください|처리 중입니다. 잠시 기다려 주세요|Verarbeitung läuft, bitte warten|Traitement en cours, veuillez patienter|Procesando, espera un momento
导出至每张照片的源文件夹|匯出至每張相片的來源資料夾|Export beside each original|各原本と同じ場所に書き出し|각 원본 폴더에 내보내기|Im jeweiligen Quellordner speichern|Exporter dans chaque dossier source|Exportar junto a cada original
按新设置重新转换|依新設定重新轉換|Convert with new settings|新しい設定で再変換|새 설정으로 다시 변환|Mit neuen Einstellungen starten|Convertir avec les nouveaux réglages|Convertir con los nuevos ajustes
设置已修改|設定已修改|Settings changed|設定が変更されました|설정이 변경됨|Einstellungen geändert|Réglages modifiés|Ajustes modificados
完成 {0} 张，失败 {1} 张|完成 {0} 張，失敗 {1} 張|{0} done · {1} failed|{0} 枚完了 · {1} 枚失敗|{0}장 완료 · {1}장 실패|{0} fertig · {1} fehlgeschlagen|Réussites · {0} · Échecs · {1}|{0} listas · {1} fallidas
取消|取消|Cancel|キャンセル|취소|Abbrechen|Annuler|Cancelar
打开照片|開啟相片|Open photos|写真を開く|사진 열기|Fotos öffnen|Ouvrir des photos|Abrir fotos
不可用|無法使用|Unavailable|利用不可|사용 불가|Nicht verfügbar|Indisponible|No disponible
预览|預覽|Preview|プレビュー|미리 보기|Vorschau|Aperçu|Vista previa
正在导出|正在匯出|Exporting|書き出し中|내보내는 중|Export läuft|Export en cours|Exportando
已导出 · 再次导出|已匯出 · 再次匯出|Exported · Export again|完了 · 再度書き出す|내보냄 · 다시 내보내기|Exportiert · Erneut exportieren|Terminé · Exporter à nouveau|Listo · Volver a exportar
{0} 张已就绪|{0} 張已就緒|{0} ready|{0} 枚準備完了|{0}장 준비 완료|{0} bereit|Prêts · {0}|Listas · {0}
导出全部|全部匯出|Export all|すべて書き出す|모두 내보내기|Alle exportieren|Tout exporter|Exportar todo
正在读取|正在讀取|Reading|読み込み中|읽는 중|Lesen|Lecture|Leyendo
HEVC 编码失败|HEVC 編碼失敗|HEVC encoding failed|HEVC エンコード失敗|HEVC 인코딩 실패|HEVC-Kodierung fehlgeschlagen|Échec de l’encodage HEVC|Falló la codificación HEVC
HEVC 解码失败|HEVC 解碼失敗|HEVC decoding failed|HEVC デコード失敗|HEVC 디코딩 실패|HEVC-Dekodierung fehlgeschlagen|Échec du décodage HEVC|Falló la decodificación HEVC
系统渲染失败|系統彩現失敗|System rendering failed|システムの描画に失敗|시스템 렌더링 실패|System-Rendering fehlgeschlagen|Échec du rendu système|Falló el renderizado del sistema
无法访问源文件夹|無法存取來源資料夾|Cannot access source folder|元のフォルダーにアクセスできません|원본 폴더에 접근할 수 없습니다|Kein Zugriff auf Quellordner|Dossier source inaccessible|No se puede acceder a la carpeta de origen
设置已更改，请重新转换|設定已變更，請重新轉換|Settings changed. Convert again.|設定が変わりました。再変換してください|설정이 변경되었습니다. 다시 변환하세요|Einstellungen geändert. Bitte neu starten.|Réglages modifiés. Relancez la conversion.|Los ajustes cambiaron. Vuelve a convertir.
请选择支持的编码格式|請選擇支援的編碼格式|Choose a supported encoding format|対応する形式を選択してください|지원하는 인코딩 형식을 선택하세요|Unterstütztes Format auswählen|Choisissez un format pris en charge|Elige un formato compatible
没有输出照片|沒有輸出相片|No output photos|出力写真がありません|출력 사진 없음|Keine Ausgabefotos|Aucune photo de sortie|No hay fotos de salida
`.trim().split("\n");
  const messages=new Map(rows.map(line=>{
    const columns=line.split("|");
    return [columns[0],columns];
  }));

  const $=id=>document.getElementById(id);
  const root=document.documentElement;
  const systemDark=matchMedia("(prefers-color-scheme: dark)");
  const language=$("language"), theme=$("theme");
  let column=0;
  window.t=(key,...args)=>{
    const text=messages.get(key)?.[column]??String(key);
    return text.replace(/\{(\d+)\}/g,(token,n)=>args[n]??token);
  };

  // Capture only the static labels. Never translate user-supplied filenames.
  const bindings=[];
  for(const elem of document.querySelectorAll("[data-i18n]")) {
    const key=elem.textContent;
    const suffix=elem.parentElement.id==="tokens"&&elem.value?"   "+elem.value:"";
    bindings.push(()=>elem.textContent=t(key)+suffix);
  }
  for(const attr of ["aria-label","title","label"]) {
    for(const elem of document.querySelectorAll("["+attr+"]")) {
      const key=elem.getAttribute(attr);
      bindings.push(()=>elem.setAttribute(attr,t(key)));
    }
  }
  function systemLanguage() {
    for(const tag of navigator.languages?.length?navigator.languages:[navigator.language]) {
      const code=tag.split("-")[0].toLowerCase();
      if(code==="zh") return /-(Hant|TW|HK|MO)\b/i.test(tag)?"zh-TW":"zh-CN";
      if(locales.includes(code)) return code;
    }
    return "en";
  }
  function translate() {
    const locale=language.value==="auto"?systemLanguage():language.value;
    root.lang=locale;
    column=locales.indexOf(locale);
    for(const render of bindings) render();
    window.dispatchEvent(new Event("pq-language"));
  }
  function recolor() {
    root.dataset.theme=theme.value==="auto"?(systemDark.matches?"dark":"light"):theme.value;
    window.dispatchEvent(new Event("pq-theme"));
  }
  function preference(select,apply) {
    const key="pq."+select.id;
    try {
      const saved=localStorage.getItem(key);
      if([...select.options].some(o=>o.value===saved)) select.value=saved;
    } catch { /* Storage may be disabled for local pages. */ }
    select.addEventListener("change",()=>{
      try {localStorage.setItem(key,select.value);} catch { /* Session only */ }
      apply();
    });
    apply();
  }
  preference(theme,recolor);
  preference(language,translate);
  window.addEventListener("languagechange",()=>{if(language.value==="auto") translate();});
  systemDark.addEventListener("change",()=>{if(theme.value==="auto") recolor();});

  const tokens=$("tokens"),name=$("template");
  name.setSelectionRange(name.value.length,name.value.length);
  tokens.addEventListener("change",()=>{
    if(name.disabled||!tokens.value) return;
    name.setRangeText(tokens.value,name.selectionStart,name.selectionEnd,"end");
    tokens.value="";
    name.focus();
    name.dispatchEvent(new Event("input",{bubbles:true}));
  });
})();
