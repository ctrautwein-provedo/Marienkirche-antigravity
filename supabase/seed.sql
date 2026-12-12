-- =============================================================================
-- GemeindeApp (Marienkirche Leipzig-Stötteritz) — Seed Data
-- Run after 0001_initial_schema.sql in Supabase SQL Editor.
-- Safe to run standalone (does not require pre-existing auth.users rows).
-- =============================================================================

-- 1. Parish Groups (13 groups from Ev.-Luth. Marienkirchgemeinde)
insert into public.parish_groups (id, name, description, category, join_mode, regular_schedule_text, meeting_place)
values
    (1, 'Kantoreichor der Marienkirche', 'Etwa 25 Sängerinnen und Sänger gestalten Liedsätze, Choräle, Motetten, Kanons sowie kleinere Kantaten, Messen und das traditionelle Adventskonzert.', 'Musik', 'RequestToJoin', 'Mittwochs, 19:30 – 21:00 Uhr (außer Sommerferien)', 'Pfarrhaus, Dorstigstraße 5'),
    (2, 'Posaunenchor Stötteritz', 'Bläserinnen und Bläser jeden Alters aus Stötteritz, Thonberg und weiteren Leipziger Gemeinden. Repertoire: Choräle, Intraden, Gospel, Swing und Volkslieder; ca. 15 Gottesdienste im Jahr.', 'Musik', 'RequestToJoin', 'Montags, 18:00 – 19:30 Uhr (außer Sommerferien)', 'Pfarrhaus, Dorstigstraße 5'),
    (3, 'Kurrende (Kinderchor)', 'Kinderchor für Vorschulkinder sowie Kinder der 1. bis 6. Klasse. Stimmbildung, Kinderlieder, Gottesdienstauftritte und ein jährliches Sommer-Musical.', 'Musik', 'Open', 'Montags, 16:00 – 16:30 Uhr (außer in den Ferien)', 'Pfarrhaus, Dorstigstraße 5'),
    (4, 'Gemeindeband „#Hashtag“', 'Die junge Band der Marienkirchgemeinde (seit 2019) für moderne Pop- und Rockmusik in Gottesdiensten, bei Gemeindefesten und Konzerten.', 'Musik', 'RequestToJoin', 'Donnerstags, 19:30 – 21:00 Uhr', 'Gemeindehaus, Dorstigstraße 5'),
    (5, 'Blockflötenquartett', 'Kammermusikalisches Ensemble unter Leitung von Christiane Oertel zur Mitgestaltung von Gottesdiensten und Konzerten.', 'Musik', 'InviteOnly', 'Nach Vereinbarung', 'Pfarrhaus, Dorstigstraße 5'),
    (6, 'Nachhaltigkeitsausschuss', 'Kreis Engagierter für Bewahrung der Schöpfung, ökofaire Beschaffung (u. a. Fairtrade-Kirchenkaffee) und ressourcenschonende Projekte in der Gemeinde.', 'Ausschuss', 'Open', 'Monatlich nach Absprache', 'Pfarrhaus, Dorstigstraße 5'),
    (7, 'Junge Gemeinde (JG)', 'Offener Treffpunkt für Jugendliche und junge Erwachsene – Austausch über Glauben, Alltag, gemeinsame Abende und Aktionen.', 'Jugend', 'Open', 'Wöchentlich am Abend', 'JG-Räume, Dorstigstraße 5'),
    (8, 'Kalles Freunde (Kindertreff)', 'Monatlicher Kindervormittag mit der Handpuppe „Kalle“ – mit biblischen Geschichten, Basteln, Singen und Entdeckungen.', 'Jugend', 'Open', 'Monatlich samstags, 09:30 – 12:00 Uhr', 'Pfarrhaus, Dorstigstraße 5'),
    (9, 'Malgruppe „Einfallspinsel“', 'Bunt gemischte Mal- und Kreativgruppe aus JG-lies, Freunden und Interessierten zum gemeinsamen Malen, Werken, Nähen und Austauschen.', 'Gemeindeleben', 'Open', 'Freitagabends ab 19:30 Uhr', 'Pfarrhaus, Dorstigstraße 5'),
    (10, 'Frauenkreis „Vergiss mein nicht“', 'Monatlicher Kreis (Frühstück oder kreativer Abend) als fröhlicher Farbtupfer im Alltag für Frauen verschiedenen Alters.', 'Gemeindeleben', 'Open', 'Monatlich nach Ankündigung', 'Pfarrhaus, Dorstigstraße 5'),
    (11, 'Gebetskreis & Morgenlob', 'Gemeinsames Beten und Innehalten: Morgenlob am Freitagmorgen in der Marienkirche sowie 14-täglicher Gebetskreis am Abend.', 'Seelsorge', 'Open', 'Gebetskreis 14-täglich Mi 18:30 Uhr · Morgenlob Fr 08:30 Uhr', 'Marienkirche / Pfarrhaus'),
    (12, 'Seniorentreff & Bibelabend', '14-täglicher Seniorentreff vormittags mit Vortrag, Gespräch, Kaffee & Kuchen (Fahrdienst auf Wunsch bestellbar) sowie monatlicher Bibelabend.', 'Seelsorge', 'Open', 'Seniorentreff 14-täglich vormittags · Bibelabend monatlich 19:00 Uhr', 'Pfarrhaus, Dorstigstraße 5'),
    (13, 'Kochgruppe & Spieleabend', 'Gemeinsames Kochen für Jung und Alt (14 bis 80 Jahre) in der Gemeindeküche sowie offene Spieleabende in geselliger Runde.', 'Gemeindeleben', 'Open', 'Einzeltermine abends, 18:00 – 20:30 Uhr', 'Gemeindeküche / Pfarrhaus, Dorstigstraße 5')
on conflict (id) do nothing;

-- 2. Calendar Events (single & recurring series)
insert into public.calendar_events (id, title, description, location, start_local, end_local, all_day, category, group_id, is_public_to_parish, recurrence_pattern, recurrence_until, cancelled_dates)
values
    (1, 'Chorprobe Kantoreichor', 'Proben für Kantaten, Motetten und Adventsmusik (außer Sommerferien).', 'Pfarrhaus, Dorstigstraße 5', '2026-12-02 19:30:00', '2026-12-02 21:00:00', false, 'Gruppe', 1, false, 'Weekly', '2027-06-30', array['2026-12-30'::date]),
    (2, 'Gebetskreis', '14-täglicher Gebetskreis der Marienkirchgemeinde.', 'Pfarrhaus, Dorstigstraße 5', '2026-12-03 18:30:00', '2026-12-03 19:30:00', false, 'Gruppe', 11, true, 'BiWeekly', '2027-06-30', '{}'),
    (3, 'Morgenlob', 'Gemeinsamer Start in den Tag mit Gebet, Psalm und Lied.', 'Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)', '2026-12-04 08:30:00', '2026-12-04 09:00:00', false, 'Gemeinde', 11, true, 'Weekly', '2027-06-30', array['2026-12-25'::date, '2027-01-01'::date]),
    (4, 'Malgruppe „Einfallspinsel“', 'Gemeinsames Malen, Werken, Nähen und Austauschen.', 'Pfarrhaus, Dorstigstraße 5', '2026-12-04 19:30:00', '2026-12-04 21:30:00', false, 'Gruppe', 9, true, 'Weekly', '2027-06-30', array['2026-12-25'::date]),
    (5, 'Adventskonzert der Kirchgemeinde', 'Chöre und Ensembles der Gemeinde gestalten einen festlichen Nachmittag (u. a. J. S. Bach BWV 62, Vivaldi Gloria & Adventslieder zum Mitsingen).', 'Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)', '2026-12-05 16:00:00', '2026-12-05 17:30:00', false, 'Konzert', 1, true, 'None', null, '{}'),
    (6, 'Probe der Kurrende (Kinderchor)', 'Vorschulkinder und Klassen 1–6 (außer in den Schulferien).', 'Pfarrhaus, Dorstigstraße 5', '2026-12-07 16:00:00', '2026-12-07 16:30:00', false, 'Gruppe', 3, false, 'Weekly', '2027-06-30', array['2026-12-28'::date]),
    (7, 'Probe Posaunenchor Stötteritz', 'Bläserprobe unter Leitung von Frieder Flesch (außer Sommerferien).', 'Pfarrhaus, Dorstigstraße 5', '2026-12-07 18:00:00', '2026-12-07 19:30:00', false, 'Gruppe', 2, false, 'Weekly', '2027-06-30', array['2026-12-28'::date]),
    (8, 'Bandprobe „#Hashtag“', 'Vorbereitung auf Familiengottesdienste und Gemeindefeste.', 'Gemeindehaus, Dorstigstraße 5', '2026-12-10 19:30:00', '2026-12-10 21:00:00', false, 'Gruppe', 4, false, 'Weekly', '2027-06-30', array['2026-12-24'::date, '2026-12-31'::date]),
    (9, 'Kindervormittag „Kalles Freunde“', 'Geschichten, Basteln, Singen & Entdecken mit Handpuppe Kalle.', 'Pfarrhaus, Dorstigstraße 5', '2026-12-12 09:30:00', '2026-12-12 12:00:00', false, 'Gruppe', 8, true, 'MonthlyNthWeekday', '2027-06-30', '{}'),
    (10, 'Seniorentreff bei Kaffee & Kuchen', 'Vortrag, Gesprächsanstoß und gemütliches Beisammensein (Fahrdienst auf Wunsch).', 'Pfarrhaus, Dorstigstraße 5', '2026-12-15 09:30:00', '2026-12-15 11:30:00', false, 'Gruppe', 12, true, 'BiWeekly', '2027-06-30', array['2026-12-29'::date]),
    (11, 'Gemeinsamer Koch- & Spieleabend im Advent', 'Kochen in der Gemeindeküche für alle von 14 bis 80 Jahren, danach Brett- und Kartenspiele.', 'Gemeindeküche, Dorstigstraße 5', '2026-12-18 18:00:00', '2026-12-18 20:30:00', false, 'Gemeinde', 13, true, 'None', null, '{}'),
    (12, '„A Festival of Nine Lessons and Carols“', 'Canzonetta-Kammerchor und Posaunenchor verbinden neun biblische Lesungen mit englischen Weihnachtschorälen und Bläsermusik.', 'Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)', '2026-12-19 17:00:00', '2026-12-19 18:30:00', false, 'Konzert', 2, true, 'None', null, '{}'),
    (13, 'Bibelabend im Pfarrhaus', 'Gemeinsames Bibelgespräch mit Pfarrer Paul Glüer.', 'Pfarrhaus, Dorstigstraße 5', '2027-01-07 19:00:00', '2027-01-07 20:00:00', false, 'Sitzung', 12, true, 'MonthlyNthWeekday', '2027-06-30', '{}'),
    (14, 'Treffen Nachhaltigkeitsausschuss', 'Planung zu ökofairem Gemeindehaus, Energie und Schöpfungszeit.', 'Pfarrhaus, Dorstigstraße 5', '2027-01-13 19:00:00', '2027-01-13 20:30:00', false, 'Sitzung', 6, true, 'MonthlyNthWeekday', '2027-06-30', '{}'),
    (15, 'Auftakt der Stötteritzer Sommerkonzerte 2027', 'Beginn der Konzertreihe (Mai bis September) mit Klassik, Jazz, Weltmusik und Klezmer.', 'Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)', '2027-05-08 17:00:00', '2027-05-08 18:30:00', false, 'Konzert', null, true, 'None', null, '{}')
on conflict (id) do nothing;

-- 3. Worship Services & Assignments
insert into public.worship_services (id, title, liturgical_day, start_local, end_local, location, has_communion, has_baptism, is_family_service, has_church_coffee, special_features, offering_purpose)
values
    (1, 'Gottesdienst mit Abendmahl und Kindergottesdienst', '2. Sonntag im Advent', '2026-12-06 10:00:00', '2026-12-06 11:00:00', 'Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)', true, false, false, true, 'Parallel Kindergottesdienst', 'Eigene Gemeinde & Kirchenmusik'),
    (2, 'Festgottesdienst – Kirchweih, mit Kindergottesdienst', '3. Sonntag im Advent · Kirchweih', '2026-12-13 10:00:00', '2026-12-13 11:00:00', 'Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)', false, false, false, true, 'Kirchweihfest & parallel Kindergottesdienst', 'Erhalt der Marienkirche Stötteritz'),
    (3, 'Gottesdienst zum 4. Advent', '4. Sonntag im Advent', '2026-12-20 10:00:00', '2026-12-20 11:00:00', 'Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)', false, false, false, false, 'Kammermusik im Advent', 'Brot für die Welt'),
    (4, 'Christvesper mit Krippenspiel', 'Heiligabend', '2026-12-24 15:00:00', '2026-12-24 16:00:00', 'Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)', false, false, true, false, 'Krippenspiel & Kurrende', 'Brot für die Welt'),
    (5, 'Festliche Christvesper an Heiligabend', 'Heiligabend', '2026-12-24 17:00:00', '2026-12-24 18:00:00', 'Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)', false, false, false, false, 'Bläser- und Chormusik', 'Brot für die Welt'),
    (6, 'Weihnachtsgottesdienst in St. Nikolai (Christfest I)', '1. Weihnachtstag', '2026-12-25 10:00:00', '2026-12-25 11:00:00', 'Nikolaikirche Leipzig (Nikolaikirchhof 3)', true, false, false, false, 'Gemeinsamer Leipziger Weihnachtsgottesdienst', null),
    (7, 'Gottesdienst zum Altjahresabend mit Abendmahl', 'Altjahresabend', '2026-12-31 17:00:00', '2026-12-31 18:00:00', 'Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)', true, false, false, false, 'Orgelmusik zum Jahreswechsel', null),
    (8, 'Bläsergottesdienst zur Jahreslosung', '2. Sonntag nach dem Christfest', '2027-01-03 10:00:00', '2027-01-03 11:00:00', 'Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)', false, false, false, true, 'Gestaltet vom Posaunenchor Stötteritz', null),
    (9, 'Familiengottesdienst mit Taufe', '1. Sonntag nach Epiphanias', '2027-01-10 10:00:00', '2027-01-10 11:15:00', 'Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)', false, true, true, true, 'Mit Gemeindeband „#Hashtag“ & Kindergottesdienst', null)
on conflict (id) do nothing;

insert into public.service_assignments (worship_service_id, role_type, assigned_group_id, allow_self_signup, status, notes)
values
    (1, 'Musik', 1, false, 'Confirmed', null),
    (1, 'Kirchner', null, true, 'Open', null),
    (1, 'Lektor', null, true, 'Open', null),
    (1, 'Kindergottesdienst', null, true, 'Open', null),
    (1, 'Kirchenkaffee', null, true, 'Open', null),
    (2, 'Musik', 2, false, 'Confirmed', null),
    (2, 'Kirchner', null, true, 'Open', null),
    (2, 'Kindergottesdienst', null, true, 'Open', null),
    (2, 'Kirchenkaffee', null, true, 'Open', null),
    (3, 'Musik', 5, false, 'Confirmed', null),
    (3, 'Kirchner', null, true, 'Open', null),
    (3, 'Lektor', null, true, 'Open', null),
    (4, 'Musik', 3, false, 'Confirmed', null),
    (4, 'Kirchner', null, true, 'Open', null),
    (4, 'Technik', null, true, 'Open', 'Mikrofone für Krippenspiel'),
    (5, 'Musik', 2, false, 'Confirmed', null),
    (5, 'Kirchner', null, true, 'Open', null),
    (5, 'Lektor', null, true, 'Open', null),
    (8, 'Musik', 2, false, 'Confirmed', null),
    (8, 'Lektor', null, true, 'Open', null),
    (8, 'Kirchenkaffee', null, true, 'Open', null),
    (9, 'Musik', 4, false, 'Confirmed', null),
    (9, 'Kirchner', null, true, 'Open', null),
    (9, 'Lektor', null, true, 'Open', null),
    (9, 'Kirchenkaffee', null, true, 'Open', null);

-- 4. Wiki Pages & Mitbringlisten
insert into public.wiki_pages (id, slug, title, category, group_id, is_kirchenvorstand_only, enable_buffet_list, buffet_title, markdown_content)
values
    (1, 'buffet-kirchweih-stoetteritz', 'Buffet & Kirchenkaffee zum Kirchweihfest (13.12.)', 'Feste & Aktionen', null, false, true, 'Mitbring-Buffet & Helferliste nach dem Kirchweihgottesdienst',
     E'## Kirchweihfest der Marienkirche am 3. Advent\n\nIm Anschluss an den **Festgottesdienst (13.12.2026, 10:00 Uhr)** laden wir herzlich ins Pfarrhaus (Dorstigstraße 5) zu Kaffee, Stollen und herzhaften Kleinigkeiten ein.\n\n### Hinweise\n- Fairtrade-Kaffee und Tee stellt der Nachhaltigkeitsausschuss bereit.\n- Kuchen und Salate können ab **09:30 Uhr** in der Pfarrhausküche abgegeben werden.\n- Bitte kurze Notiz ergänzen, falls etwas vegan, vegetarisch oder nussfrei ist.'),
    (2, 'nine-lessons-and-carols', 'Vorbereitung: A Festival of Nine Lessons and Carols (19.12.)', 'Kirchenmusik & Konzerte', null, false, true, 'Helfer- & Punschliste für den 19.12.',
     E'## Lebendiger Stötteritzer Adventskalender in der Marienkirche\n\nAm **Samstag, 19. Dezember 2026 um 17:00 Uhr** gestalten der Canzonetta-Kammerchor und unser Posaunenchor die traditionelle Adventsfeier mit neun Lesungen und Weihnachtschorälen.\n\n- **16:00 Uhr**: Aufbau der Notenpulte und Kerzenanzünden in der Marienkirche\n- **17:00 Uhr**: Beginn (*Eintritt frei, Spende erbeten*)\n- **Danach**: Warmer Punsch und Begegnung vor dem Portal'),
    (3, 'kirchner-leitfaden-marienkirche', 'Leitfaden für Kirchner & Lektoren in der Marienkirche', 'Gottesdienst', null, false, false, null,
     E'## Checkliste für den Sonntagsgottesdienst (10:00 Uhr)\n\n1. **09:15 Uhr**: Marienkirche (Lochmannstraße 1) aufschließen, Beleuchtung und Heizung prüfen, Altarkerzen anzünden.\n2. **09:30 Uhr**: Liednummern stecken und Mikrofone für Pfarrperson, Lektorat und Ensembles testen.\n3. **Kindergottesdienst**: Raum im Pfarrhaus vorbereiten; die Kinder starten gemeinsam in der Kirche und gehen nach dem Eingangslied rüber.\n4. **Bei Abendmahl**: Kelche, Hostien und Traubensaft auf dem Altar bereitstellen.'),
    (4, 'posaunenchor-repertoire', 'Proben- & Einsatzplan Posaunenchor Stötteritz', 'Gruppen-Wiki', 2, false, true, 'Aufbau & Notenpulte für die kommenden Einsätze',
     E'## Einsätze im Dezember 2026 & Januar 2027\n\n- **13.12.2026, 10:00 Uhr**: Kirchweihfest in der Marienkirche\n- **19.12.2026, 17:00 Uhr**: Nine Lessons and Carols (gemeinsam mit Canzonetta-Kammerchor)\n- **24.12.2026, 17:00 Uhr**: Christvesper in der Marienkirche\n- **03.01.2027, 10:00 Uhr**: Bläsergottesdienst zur Jahreslosung'),
    (5, 'kv-geschaeftsordnung-und-ausschuesse', 'Geschäftsordnung, Ausschüsse & Zuständigkeiten im KV', 'Kirchenvorstand', null, true, false, null,
     E'## Geschäftsordnung & Ausschüsse des Kirchenvorstands\n\nDieser Wiki-Bereich ist **ausschließlich für Mitglieder des Kirchenvorstands** sowie Admin-Konten sichtbar.\n\n### Ausschüsse & Zuständigkeiten\n- **Bau- & Grundstücksausschuss:** Laufende Bauunterhaltung von Marienkirche und Pfarrhaus (Dorstigstraße 5)\n- **Finanzausschuss:** Haushaltsüberwachung, Kollektenplan, Rücklagen und Spendenabrechnung\n- **Gemeindebrief & Kommunikation:** Abstimmung der Schwerpunktthemen und offiziellen Stellungnahmen'),
    (6, 'kv-bau-und-finanzplanung-2027', 'Bau- & Haushaltsplanung 2027 (Vertraulich)', 'Finanzen & Bau', null, true, true, 'Offene Prüfpunkte vor der Sitzung',
     E'## Bau- & Haushaltsplanung 2027 (Vertrauliche KV-Arbeitsseite)\n\nHier sammeln wir Kostenvoranschläge, Prüfaufträge und Beschlussvorlagen für die Haushaltsberatung 2027.\n\n### Schwerpunkte 2027\n- Überprüfung der Kirchenbeleuchtung (LED-Umrüstung im Kirchenschiff)\n- Turnusmäßige Orgelwartung im Frühjahr 2027\n- Energie- und Heizkostenvergleich Pfarrhaus / Kirche')
on conflict (id) do nothing;

insert into public.wiki_buffet_items (wiki_page_id, item_name, needed_count, dietary_or_helper_note, sort_order)
values
    (1, 'Christstollen oder Gebäckplatte', 1, 'mit Rosinen', 1),
    (1, 'Blechkuchen (Apfel oder Quark)', 1, null, 2),
    (1, 'Herzhafte Häppchen / Laugenstangen', 1, 'vegetarisch', 3),
    (1, 'Fairtrade-Kaffee kochen (ab 09:30 Uhr)', 1, null, 4),
    (1, 'Tische & Geschirr im Pfarrhaus herrichten', 1, null, 5),
    (2, 'Programmhefte an den Eingängen verteilen', 1, null, 1),
    (2, 'Altar- und Fensterkerzen anzünden', 1, null, 2),
    (2, '2 Thermoskannen Kinderpunsch mitbringen', 1, null, 3),
    (4, 'Notenpulte & Pultleuchten für 19.12. aufbauen', 1, null, 1),
    (4, 'Chormappen für den 03.01. sortieren', 1, null, 2),
    (6, 'Zweites Vergleichsangebot für Beleuchtung im Altarraum einholen', 1, 'Bauausschuss', 1),
    (6, 'Kirchensteuerzuweisung & Spendenstand Q4 zusammenstellen', 1, 'Finanzausschuss', 2);

-- 5. Chat Channels (Public + 1 per Parish Group)
insert into public.chat_channels (slug, name, topic, group_id, is_direct_message)
values
    ('allgemein', '# allgemein', 'Neuigkeiten & Fragen in der Marienkirchgemeinde Leipzig-Stötteritz', null, false),
    ('stoetteritzer-konzerte', '# stötteritzer-konzerte', 'Adventskonzert, Nine Lessons and Carols & Sommerkonzerte', null, false),
    ('mitfahrgelegenheiten', '# mitfahrgelegenheiten', 'Fahrgemeinschaften zu Gottesdiensten & Seniorentreff', null, false),
    ('gruppe-1', 'Kantoreichor der Marienkirche', 'Gruppenchat: Kantoreichor der Marienkirche', 1, false),
    ('gruppe-2', 'Posaunenchor Stötteritz', 'Gruppenchat: Posaunenchor Stötteritz', 2, false),
    ('gruppe-3', 'Kurrende (Kinderchor)', 'Gruppenchat: Kurrende (Kinderchor)', 3, false),
    ('gruppe-4', 'Gemeindeband „#Hashtag“', 'Gruppenchat: Gemeindeband „#Hashtag“', 4, false),
    ('gruppe-5', 'Blockflötenquartett', 'Gruppenchat: Blockflötenquartett', 5, false),
    ('gruppe-6', 'Nachhaltigkeitsausschuss', 'Gruppenchat: Nachhaltigkeitsausschuss', 6, false),
    ('gruppe-7', 'Junge Gemeinde (JG)', 'Gruppenchat: Junge Gemeinde (JG)', 7, false),
    ('gruppe-8', 'Kalles Freunde (Kindertreff)', 'Gruppenchat: Kalles Freunde (Kindertreff)', 8, false),
    ('gruppe-9', 'Malgruppe „Einfallspinsel“', 'Gruppenchat: Malgruppe „Einfallspinsel“', 9, false),
    ('gruppe-10', 'Frauenkreis „Vergiss mein nicht“', 'Gruppenchat: Frauenkreis „Vergiss mein nicht“', 10, false),
    ('gruppe-11', 'Gebetskreis & Morgenlob', 'Gruppenchat: Gebetskreis & Morgenlob', 11, false),
    ('gruppe-12', 'Seniorentreff & Bibelabend', 'Gruppenchat: Seniorentreff & Bibelabend', 12, false),
    ('gruppe-13', 'Kochgruppe & Spieleabend', 'Gruppenchat: Kochgruppe & Spieleabend', 13, false)
on conflict (slug) do nothing;

-- 6. Council Meetings (Kirchenvorstand)
insert into public.council_meetings (id, title, start_local, end_local, location, agenda_markdown, notes, devotion_topic, protocol_status, draft_protocol_markdown, approved_protocol_markdown, protocol_approved_on, approval_number, approved_in_meeting_note)
values
    (1, 'Ordentliche KV-Sitzung November 2026', '2026-11-12 19:00:00', '2026-11-12 21:00:00', 'Pfarrhaus, Dorstigstraße 5',
     'TOP 1 Begrüßung · TOP 2 Haushaltsentwurf 2027 · TOP 3 Advent & Weihnachten · TOP 4 Verschiedenes',
     'Protokoll in der Dezember-Sitzung abgenommen.', 'Psalm 121', 'Approved',
     E'## Protokoll der ordentlichen Kirchenvorstandssitzung vom 12.11.2026\n\n### TOP 1: Begrüßung & Feststellung der Beschlussfähigkeit\nDer Kirchenvorstand ist mit 8 von 9 Mitgliedern beschlussfähig.\n\n### TOP 2: Haushaltsentwurf 2027\nEinstimmig freigegeben (8 Ja, 0 Nein, 0 Enthaltungen).',
     E'## Protokoll der ordentlichen Kirchenvorstandssitzung vom 12.11.2026\n\n### TOP 1: Begrüßung & Feststellung der Beschlussfähigkeit\nDer Kirchenvorstand ist mit 8 von 9 Mitgliedern beschlussfähig.\n\n### TOP 2: Haushaltsentwurf 2027\nEinstimmig freigegeben (8 Ja, 0 Nein, 0 Enthaltungen).',
     '2026-12-03', 'KV-2026-10', 'Einstimmig abgenommen (8 Ja, 0 Nein, 0 Enthaltungen)'),
    (2, 'Ordentliche KV-Sitzung Dezember 2026', '2026-12-03 19:00:00', '2026-12-03 21:00:00', 'Pfarrhaus, Dorstigstraße 5',
     'TOP 1 Protokoll 12.11. · TOP 2 Kirchweihfest & Advent · TOP 3 Bauausschuss · TOP 4 Neujahrsempfang',
     'Vorläufiges Protokoll liegt zur Durchsicht und Abnahme in der Januar-Sitzung bereit.', 'Jesaja 40,1–5', 'Draft',
     E'## Vorläufiges Protokoll: Ordentliche KV-Sitzung vom 03.12.2026\n\n### TOP 1: Genehmigung des Protokolls vom 12.11.2026\nEinstimmig abgenommen (KV-2026-10).\n\n### TOP 2: Bauausschuss – Orgelwartung & Beleuchtung\nAngebote werden bis zur Januar-Sitzung geprüft.',
     null, null, null, null),
    (3, 'KV-Sitzung Januar 2027 – Jahresplanung', '2027-01-14 19:00:00', '2027-01-14 21:00:00', 'Pfarrhaus, Dorstigstraße 5',
     E'## Tagesordnung: KV-Sitzung Januar 2027 – Jahresplanung\n\n1. **Andacht & Ankommen** *(Dienst noch offen – gerne übernehmen)*\n2. **Abnahme des vorläufigen Protokolls vom 03.12.2026**\n3. **Jahresplanung 2027:** Konzerte, Gemeindeausflug, Konfirmation, Sommerkirche\n4. **Haushalt & Bau:** Aktuelle Angebote aus dem Bauausschuss\n5. **Sonstiges & nächste Termine**',
     'Bitte Aufgaben für Protokoll und Andacht frühzeitig übernehmen.', null, 'None',
     null, null, null, null, null)
on conflict (id) do nothing;

-- Advance identity sequences safely after explicit IDs
select setval(pg_get_serial_sequence('public.parish_groups', 'id'), coalesce((select max(id) from public.parish_groups), 1));
select setval(pg_get_serial_sequence('public.calendar_events', 'id'), coalesce((select max(id) from public.calendar_events), 1));
select setval(pg_get_serial_sequence('public.worship_services', 'id'), coalesce((select max(id) from public.worship_services), 1));
select setval(pg_get_serial_sequence('public.wiki_pages', 'id'), coalesce((select max(id) from public.wiki_pages), 1));
select setval(pg_get_serial_sequence('public.council_meetings', 'id'), coalesce((select max(id) from public.council_meetings), 1));
