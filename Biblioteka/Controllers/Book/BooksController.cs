using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using System.Text.RegularExpressions;

namespace Biblioteka.ViewControllers.Books
{
    public class BooksController : Controller
    {
        private readonly LibraryDbContext _db;

        public BooksController(LibraryDbContext db)
        {
            _db = db;
        }

        // Lista książek z wyszukiwaniem (title/author/ISBN) oraz operatorami logicznymi
        public async Task<IActionResult> Index(int? categoryId, int[] tagIds, string? search)
        {
            var query = _db.Books
                .Include(b => b.Category)
                .Include(b => b.BookTags)
                    .ThenInclude(bt => bt.Tag)
                .AsQueryable();

            // Filtrowanie po kategorii (z podkategoriami)
            if (categoryId.HasValue)
            {
                var categoryIds = new List<int> { categoryId.Value };
                categoryIds.AddRange(GetAllSubcategoryIds(categoryId.Value));
                query = query.Where(b => categoryIds.Contains(b.CategoryId));
            }

            // Filtrowanie po tagach (AND - wszystkie tagi muszą być przypisane)
            if (tagIds != null && tagIds.Length > 0)
            {
                query = query.Where(b => tagIds.All(tagId => b.BookTags.Any(bt => bt.TagId == tagId)));
            }

            // Wyszukiwanie tekstowe z operatorami AND/OR/NOT
            if (!string.IsNullOrWhiteSpace(search))
            {
                var expr = BuildSearchExpression(search.Trim());
                if (expr != null)
                {
                    query = query.Where(expr);
                }
            }

            var books = await query.ToListAsync();

            // Pobierz kategorie dla drzewa i tagi dla filtra
            var allCategories = await _db.Categories.ToListAsync();
            var categories = allCategories
                .Where(c => c.ParentCategoryId == null)
                .ToList();
            foreach (var category in categories)
            {
                LoadCategoryChildren(category, allCategories);
            }

            var tags = await _db.Tags
                .OrderBy(t => t.Name)
                .ToListAsync();

            ViewBag.Categories = categories;
            ViewBag.Tags = tags;
            ViewBag.SelectedCategoryId = categoryId;
            ViewBag.SelectedTagIds = tagIds ?? Array.Empty<int>();
            ViewBag.Search = search ?? string.Empty;

            return View(books);
        }

        // Szczegóły książki
        public async Task<IActionResult> Details(int id)
        {
            var book = await _db.Books
                .Include(b => b.Category)
                .Include(b => b.BookTags)
                    .ThenInclude(bt => bt.Tag)
                .Include(b => b.Files)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (book == null)
                return NotFound();

            return View(book);
        }

        // --------------------------
        // Parser wyszukiwania (AND/OR/NOT)
        // --------------------------
        private Expression<Func<Book, bool>>? BuildSearchExpression(string input)
        {
            var tokens = Tokenize(input);
            if (tokens.Count == 0) return null;

            var rpn = ToRpn(tokens);
            var param = Expression.Parameter(typeof(Book), "b");
            var stack = new Stack<Expression>();

            foreach (var tok in rpn)
            {
                if (tok.Type == TokenType.Term)
                {
                    var term = tok.Value!;
                    if (term.Length >= 2 && term.StartsWith("\"") && term.EndsWith("\""))
                        term = term.Substring(1, term.Length - 2);

                    Expression MakeContains(string propName)
                    {
                        var prop = Expression.PropertyOrField(param, propName);
                        var nullCheck = Expression.NotEqual(prop, Expression.Constant(null, typeof(string)));
                        var containsMethod = typeof(string).GetMethod("Contains", new[] { typeof(string) })!;
                        var call = Expression.Call(prop, containsMethod, Expression.Constant(term));
                        return Expression.AndAlso(nullCheck, call);
                    }

                    var titleExpr = MakeContains(nameof(Book.Title));
                    var authorExpr = MakeContains(nameof(Book.Author));
                    var isbnExpr = MakeContains(nameof(Book.ISBN));

                    var anyOf = Expression.OrElse(titleExpr, Expression.OrElse(authorExpr, isbnExpr));
                    stack.Push(anyOf);
                }
                else if (tok.Type == TokenType.Operator)
                {
                    var op = tok.Value!.ToUpperInvariant();
                    if (op == "NOT")
                    {
                        if (stack.Count < 1) return null;
                        var a = stack.Pop();
                        stack.Push(Expression.Not(a));
                    }
                    else if (op == "AND" || op == "OR")
                    {
                        if (stack.Count < 2) return null;
                        var right = stack.Pop();
                        var left = stack.Pop();
                        if (op == "AND")
                            stack.Push(Expression.AndAlso(left, right));
                        else
                            stack.Push(Expression.OrElse(left, right));
                    }
                }
            }

            if (stack.Count != 1) return null;
            var body = stack.Pop();
            return Expression.Lambda<Func<Book, bool>>(body, param);
        }

        private enum TokenType { Term, Operator, LeftParen, RightParen }
        private record Token(TokenType Type, string? Value);

        private List<Token> Tokenize(string input)
        {
            var tokens = new List<Token>();
            var pattern = @"(?<phrase>""[^""]+"")|(?<paren>[\(\)])|(?<word>\S+)";
            foreach (Match m in Regex.Matches(input, pattern))
            {
                if (m.Groups["phrase"].Success)
                    tokens.Add(new Token(TokenType.Term, m.Groups["phrase"].Value));
                else if (m.Groups["paren"].Success)
                {
                    var p = m.Groups["paren"].Value;
                    tokens.Add(new Token(p == "(" ? TokenType.LeftParen : TokenType.RightParen, p));
                }
                else if (m.Groups["word"].Success)
                {
                    var w = m.Groups["word"].Value;
                    var up = w.ToUpperInvariant();
                    if (up == "AND" || up == "OR" || up == "NOT")
                        tokens.Add(new Token(TokenType.Operator, up));
                    else
                        tokens.Add(new Token(TokenType.Term, w));
                }
            }
            return tokens;
        }

        private int Precedence(string op)
        {
            return op switch
            {
                "NOT" => 3,
                "AND" => 2,
                "OR" => 1,
                _ => 0
            };
        }

        private List<Token> ToRpn(List<Token> tokens)
        {
            var output = new List<Token>();
            var ops = new Stack<Token>();

            foreach (var t in tokens)
            {
                if (t.Type == TokenType.Term)
                    output.Add(t);
                else if (t.Type == TokenType.Operator)
                {
                    var o1 = t;
                    while (ops.Count > 0 && ops.Peek().Type == TokenType.Operator)
                    {
                        var o2 = ops.Peek();
                        if (Precedence(o1.Value!) <= Precedence(o2.Value!))
                            output.Add(ops.Pop());
                        else break;
                    }
                    ops.Push(o1);
                }
                else if (t.Type == TokenType.LeftParen)
                    ops.Push(t);
                else if (t.Type == TokenType.RightParen)
                {
                    while (ops.Count > 0 && ops.Peek().Type != TokenType.LeftParen)
                        output.Add(ops.Pop());
                    if (ops.Count > 0 && ops.Peek().Type == TokenType.LeftParen)
                        ops.Pop();
                }
            }

            while (ops.Count > 0)
                output.Add(ops.Pop());

            return output;
        }

        // --------------------------
        // Pomocnicze (kategorie i drzewo)
        // --------------------------
        private List<int> GetAllSubcategoryIds(int categoryId)
        {
            var subcategoryIds = new List<int>();
            var directChildren = _db.Categories
                .Where(c => c.ParentCategoryId == categoryId)
                .Select(c => c.Id)
                .ToList();

            foreach (var childId in directChildren)
            {
                subcategoryIds.Add(childId);
                subcategoryIds.AddRange(GetAllSubcategoryIds(childId));
            }

            return subcategoryIds;
        }

        private void LoadCategoryChildren(Category category, List<Category> allCategories)
        {
            category.Children = allCategories
                .Where(c => c.ParentCategoryId == category.Id)
                .ToList();

            foreach (var child in category.Children)
            {
                LoadCategoryChildren(child, allCategories);
            }
        }
    }
}
