# CelestiX v80 · 46

Включены CodeRebirth 1.6.9 (стабильная DawnLib 0.9.27), Diversity 3.1.0, InsanityRemastered 1.2.1, FairAI 1.6.2 и LethalHands 23.0.2. Дополнительно установлены ReXuvination 1.1.0, GraphicsAPI 1.0.0 и LethalEmotesAPI 1.18.0. Для совместной игры обновите хост и все клиенты.

Изменения совместимости находятся в V80.cs и patch.ps1. Сценарий рассчитан на указанные версии. Для сборки используйте compile.ps1, fields.ps1 и verify.ps1 из changes/45/compat с текущими исходниками, запускайте patch.ps1 вместо adapt.ps1. Расположите пять исходных DLL в каталогах с названиями соответствующих пакетов.

Diversity Remastered автора IntegrityChaos распространяется на условиях [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/). [Оригинал](https://thunderstore.io/c/lethal-company/p/IntegrityChaos/Diversity/). Для модифицированной версии действуют те же условия. В адаптации обновлены обращения к игровому API, обработка пустых списков и загрузка ресурсов. Неизменённый файл Diversity Remastered.dll из архива хранится как Diversity/original.data. Рядом с адаптированной DLL должны находиться DiversityDungeonGen.dll и DiversityLib.dll.

Для проверки в группе нужны новый заход на луну, подключение второго клиента, проверка кулаков и эмоций, урона турелей, синхронизации предметов и событий рассудка.

Заставки Diversity по умолчанию выключены для совместимости с DawnLib и NilsHUD. Их можно включить вручную в Chaos.Diversity.cfg, раздел Cutscene. Принудительный показ при первом запуске убран.
