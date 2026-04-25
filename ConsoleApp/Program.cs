using System;
using System.IO;
using System.Runtime.InteropServices;
using Core;

namespace PSProject.ConsoleApp
{
    class Program
    {
        [DllImport("kernel32.dll")] static extern bool SetConsoleCP(uint cp);
        [DllImport("kernel32.dll")] static extern bool SetConsoleOutputCP(uint cp);

        static readonly PsDatabase _db = new PsDatabase();
        static bool _running = true;

        static void Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.InputEncoding = System.Text.Encoding.UTF8;
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                SetConsoleCP(65001);       
                SetConsoleOutputCP(65001);  
            }
            Console.WriteLine("Система управления спецификациями v1.0");
            Console.WriteLine("Введите Help для списка команд.");
            Console.WriteLine();

            while (_running)
            {
                Console.Write("PS> ");
                string line = Console.ReadLine();
                if (line == null) break;
                line = line.Trim();
                if (line.Length == 0) continue;
                try { ExecuteCommand(line); }
                catch (Exception ex) { Error(ex.Message); }
            }
        }

        static void ExecuteCommand(string line)
        {
            int spaceIdx = line.IndexOf(' ');
            string cmd = (spaceIdx < 0 ? line : line[..spaceIdx]).ToUpperInvariant();
            string args = (spaceIdx < 0 ? "" : line[(spaceIdx + 1)..]).Trim();

            switch (cmd)
            {
                case "CREATE": CmdCreate(args); break;
                case "OPEN": CmdOpen(args); break;
                case "INPUT": CmdInput(args); break;
                case "DELETE": CmdDelete(args); break;
                case "RESTORE": CmdRestore(args); break;
                case "TRUNCATE": CmdTruncate(); break;
                case "PRINT": CmdPrint(args); break;
                case "HELP": CmdHelp(args); break;
                case "EXIT": CmdExit(); break;
                default:
                    Error($"Неизвестная команда: {cmd}");
                    break;
            }
        }


        static void CmdCreate(string args)
        {

            int parenOpen = args.IndexOf('(');
            int parenClose = args.LastIndexOf(')');
            if (parenOpen < 0 || parenClose < 0)
                throw new ArgumentException("Синтаксис: Create имяФайла(длинаИмени[, имяPrs])");

            string fileName = args[..parenOpen].Trim();
            string[] inner = args[(parenOpen + 1)..parenClose].Split(',');
            short dataLen;
            if (!short.TryParse(inner[0].Trim(), out dataLen) || dataLen < 2 || dataLen > 255)
                throw new ArgumentException("Длина имени компонента должна быть 2..255");

            string prsName = inner.Length > 1 ? inner[1].Trim() : null;

            string prdPath = Path.ChangeExtension(fileName, ".prd");

            if (File.Exists(prdPath))
            {
                
                bool validSig = false;
                try
                {
                    using var fs = new FileStream(prdPath, FileMode.Open, FileAccess.Read);
                    using var br = new System.IO.BinaryReader(fs);
                    validSig = br.ReadByte() == 'P' && br.ReadByte() == 'S';
                }
                catch { }

                if (!validSig)
                    throw new InvalidDataException($"Файл '{prdPath}' существует, но имеет неверную сигнатуру");

                Console.Write($"Файл '{prdPath}' существует. Перезаписать? (y/n): ");
                string answer = Console.ReadLine()?.Trim().ToLower();
                if (answer != "y" && answer != "yes" && answer != "д" && answer != "да")
                {
                    Console.WriteLine("Отменено.");
                    return;
                }
            }

            if (_db.IsOpen) _db.Close();
            _db.Create(prdPath, (short)(dataLen + 1), prsName);  
            Console.WriteLine($"Файлы созданы: {_db.PrdPath}, {_db.PrsPath}");
        }

        static void CmdOpen(string args)
        {
            if (string.IsNullOrWhiteSpace(args))
                throw new ArgumentException("Синтаксис: Open имяФайла");
            if (_db.IsOpen) _db.Close();
            _db.Open(args.Trim());
            Console.WriteLine($"Открыто: {_db.PrdPath}");
        }

        static void CmdInput(string args)
        {
            RequireOpen();
            int p1 = args.IndexOf('(');
            int p2 = args.LastIndexOf(')');
            if (p1 < 0 || p2 < 0)
                throw new ArgumentException("Синтаксис: Input (имяКомпонента, Тип) или Input (имяКомпонента/имяКомплектующего[:количество])");

            string inner = args[(p1 + 1)..p2].Trim();

            if (inner.Contains('/'))
            {
                var parts = inner.Split('/', 2);
                string parent = parts[0].Trim();
                string childPart = parts[1].Trim();
                short qty = 1;
                string childName = childPart;
                if (childPart.Contains(':'))
                {
                    var childParts = childPart.Split(':', 2);
                    childName = childParts[0].Trim();
                    if (!short.TryParse(childParts[1].Trim(), out qty) || qty < 1)
                        throw new ArgumentException("Количество должно быть положительным целым числом");
                }

                _db.InputSpec(parent, childName, qty);
                Console.WriteLine($"'{childName}' добавлен в спецификацию '{parent}'" + (qty > 1 ? $" x{qty}" : ""));
            }
            else
            {
                var parts = inner.Split(',', 2);
                if (parts.Length < 2)
                    throw new ArgumentException("Укажите тип: Изделие, Узел или Деталь");
                string name = parts[0].Trim();
                string typeStr = parts[1].Trim();
                ComponentType t = ParseType(typeStr);
                _db.InputComponent(name, t);
                Console.WriteLine($"'{name}' ({typeStr}) добавлен");
            }
        }

        static void CmdDelete(string args)
        {
            RequireOpen();
            string inner = ExtractParens(args);
            if (inner.Contains('/'))
            {
                var parts = inner.Split('/', 2);
                _db.DeleteSpec(parts[0].Trim(), parts[1].Trim());
                Console.WriteLine("Запись помечена на удаление");
            }
            else
            {
                _db.DeleteComponent(inner);
                Console.WriteLine($"'{inner}' помечен на удаление");
            }
        }


        static void CmdRestore(string args)
        {
            RequireOpen();
            string inner = ExtractParens(args);
            _db.Restore(inner);
            Console.WriteLine("Восстановлено");
        }
        static void CmdTruncate()
        {
            RequireOpen();
            _db.Truncate();
            Console.WriteLine("Усечение выполнено");
        }

        static void CmdPrint(string args)
        {
            RequireOpen();
            string inner = ExtractParens(args);
            if (inner == "*")
                Console.Write(_db.PrintAll());
            else
                Console.Write(_db.PrintComponent(inner));
        }

        static void CmdHelp(string args)
        {
            string helpText = @"Список команд:
  Create имяФайла(макс.ДлинаИмени[, имяPrs])  -  Создать новую базу данных.
  Open имяФайла  -  Открыть существующую базу данных.
  Input (имяКомпонента, Тип)  -  Добавить компонент. Тип: Изделие | Узел | Деталь
  Input (имяКомпонента/имяКомплектующего[:количество])  -  Добавить комплектующее в спецификацию. Количество опционально, по умолчанию 1.
  Delete (имяКомпонента)  -  Логически удалить компонент.
  Delete (имяКомпонента/имяКомплектующего)  -  Логически удалить комплектующее из спецификации.
  Restore (имяКомпонента)  -  Восстановить компонент.
  Restore (*)  -  Восстановить все удалённые компоненты.
  Truncate  -  Физически удалить помеченные записи.
  Print (имяКомпонента)  -  Вывести спецификацию компонента.
  Print (*) -   Вывести список всех компонентов.
  Help [имяФайла]  -  Вывести эту справку.
  Exit  -  Завершить работу.
";
            if (!string.IsNullOrWhiteSpace(args))
            {
                File.WriteAllText(args.Trim(), helpText, System.Text.Encoding.UTF8);
                Console.WriteLine($"Справка записана в '{args.Trim()}'");
            }
            else
            {
                Console.Write(helpText);
            }
        }
        static void CmdExit()
        {
            if (_db.IsOpen) _db.Close();
            Console.WriteLine("До свидания.");
            _running = false;
        }

        static void RequireOpen()
        {
            if (!_db.IsOpen)
                throw new InvalidOperationException("База данных не открыта. Используйте Create или Open.");
        }

        static void Error(string msg)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"Ошибка: {msg}");
            Console.ResetColor();
        }

        static string ExtractParens(string s)
        {
            int p1 = s.IndexOf('(');
            int p2 = s.LastIndexOf(')');
            if (p1 >= 0 && p2 > p1) return s[(p1 + 1)..p2].Trim();
            return s.Trim();
        }

        static ComponentType ParseType(string s)
        {
            string lower = s.Trim().ToLowerInvariant();
            return lower switch
            {
                "изделие" or "product" or "produit" or "0" => ComponentType.Product,
                "узел" or "node" or "noeud" or "1" => ComponentType.Node,
                "деталь" or "part" or "pièce"
                          or "piece" or "2" => ComponentType.Part,
                _ => throw new ArgumentException(
                    $"Неизвестный тип: '{s}'. Допустимые: Изделие, Узел, Деталь")
            };
        }
    }
}