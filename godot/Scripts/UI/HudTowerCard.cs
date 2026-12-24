using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The top of the column: Core's <see cref="TowerCard"/> as one line, a note, or a stage's card
    /// with its blueprint, its bar and a row for each good (docs/hud-design.md §2.4).
    /// </summary>
    public sealed class HudTowerCard : IHudPiece
    {
        private const float Left = HudStyle.Inset;
        private const float Right = HudColumn.Width - HudStyle.Inset;

        // A stage: the blueprint down the left, everything else beside it.
        private const float BlueprintX = 8f;
        private const float BlueprintWidth = 64f;
        private const float BesideX = 80f; // no further: "Chronometer Core" and "99 of 2 a min" share a row
        private const float TitleTop = 8f;
        private const float BarTop = 33f;
        private const float BarHeight = 10f;
        private const float SentenceTop = 46f;
        private const float SentenceHeight = 32f; // two lines: what stopped the stage can need both
        private const float GoodsTop = 80f;
        private const float GoodHeight = 36f;
        private const float Foot = 8f;
        private const int LeastGoods = 2; // a stage of one is as tall, for the blueprint

        // A note: a title over a sentence as long as it likes.
        private const float NoteSentenceTop = 34f;
        private const float NoteFoot = 12f;

        private static readonly Color TitleInk = Ugui.ToGodot(HudColours.Title);
        private static readonly Color TextInk = Ugui.ToGodot(HudColours.Text);
        private static readonly Color QuietInk = Ugui.ToGodot(HudColours.Quiet);
        private static readonly Color AlarmInk = Ugui.ToGodot(HudColours.Alarm);
        private static readonly Color DoneInk = Ugui.ToGodot(HudColours.Done);
        private static readonly Color PaceInk = Ugui.ToGodot(HudColours.Pace);
        private static readonly Color BarBrass = Ugui.ToGodot(HudColours.Bar);

        private readonly TextureRect _icon;
        private readonly Label _line = HudStyle.Sentence("Line", TextInk);
        private readonly Label _title = HudStyle.Title("Title", "", TitleInk);
        private readonly Label _stage = Ugui.Text("Stage", "", HudStyle.SentenceSize, QuietInk, align: 4);
        private readonly Label _sentence = HudStyle.Sentence("Sentence", TextInk);
        private readonly HudBar _progress = new HudBar { Name = "Progress", Edge = 2f };
        private readonly HudBlueprint _blueprint = new HudBlueprint { Name = "Blueprint" };
        private readonly List<GoodRow> _goods = new List<GoodRow>();
        private TowerCardKind? _kind;

        public HudTowerCard()
        {
            Plate = HudStyle.Plate("ClockTower");
            var picture = GD.Load<Texture2D>("res://art/UI/Hud/hud_icon_tower.png");
            _icon = new TextureRect { Name = "Icon", Texture = picture, MouseFilter = Control.MouseFilterEnum.Ignore };
            _icon.Position = new Vector2(Left, Mathf.Floor((HudColumn.LineHeight - picture.GetHeight()) / 2f));
            _blueprint.Position = new Vector2(BlueprintX, 0f);
            _progress.Position = new Vector2(BesideX, BarTop);
            _progress.Size = new Vector2(Right - BesideX, BarHeight);
            foreach (Control child in new Control[] { _icon, _line, _title, _stage, _sentence, _progress, _blueprint })
            {
                Plate.AddChild(child);
            }
        }

        public Panel Plate { get; }

        // As drawn, for scenarios. The title is a line's whole text.
        public TowerCardKind Kind => _kind ?? TowerCardKind.Line;
        public string TitleText => Kind == TowerCardKind.Line ? _line.Text : _title.Text;
        public string StageText => _stage.Visible ? _stage.Text : "";
        public string SentenceText => _sentence.Visible ? _sentence.Text : "";
        public HudBar Progress => _progress;
        public HudBlueprint Blueprint => _blueprint;
        public IReadOnlyList<GoodRow> Goods => _goods.Where(g => g.Name.Visible).ToList();

        public float Show(SandboxWorld world) => Show(TowerCard.For(world));

        /// <summary>Draws <paramref name="card"/>; a scenario gives it the longest there can be.</summary>
        public float Show(TowerCard card)
        {
            if (card.Kind != _kind)
            {
                _kind = card.Kind;
                HudStyle.SetRiveted(Plate, card.Kind != TowerCardKind.Line);
                _icon.Visible = _line.Visible = card.Kind == TowerCardKind.Line;
                _title.Visible = _sentence.Visible = card.Kind != TowerCardKind.Line;
                _stage.Visible = _progress.Visible = _blueprint.Visible = card.Kind == TowerCardKind.Stage;
            }
            ShowGoods(card);
            switch (card.Kind)
            {
                case TowerCardKind.Line:
                    _line.Text = card.Title;
                    float x = Left + _icon.Texture.GetWidth() + 8f;
                    return HudColumn.PlaceLine(_line, x, Right - x);
                case TowerCardKind.Note:
                    return ShowNote(card);
                default:
                    return ShowStage(card);
            }
        }

        private float ShowNote(TowerCard card)
        {
            _title.Text = card.Title;
            HudStyle.SetInk(_title, card.IsDone ? DoneInk : TitleInk);
            PlaceTitle(Left, Right);
            _sentence.Text = card.Sentence;
            HudStyle.SetInk(_sentence, TextInk);
            float height = HudStyle.HeightAt(_sentence, Right - Left);
            _sentence.Position = new Vector2(Left, NoteSentenceTop);
            return NoteSentenceTop + height + NoteFoot;
        }

        private float ShowStage(TowerCard card)
        {
            float height = GoodsTop + Mathf.Max(LeastGoods, card.Goods.Count) * GoodHeight + Foot;

            float stage = HudStyle.WidthOf(_stage, card.Stage);
            _stage.Text = card.Stage;
            _stage.Size = new Vector2(stage, 0f);
            _stage.Position = new Vector2(Right - stage, TitleTop + 4f); // its feet on the title's line
            _title.Text = card.Title;
            HudStyle.SetInk(_title, TitleInk);
            PlaceTitle(BesideX, Right - stage - 6f);

            _progress.Show(card.Progress, BarBrass);
            _sentence.Text = card.Sentence;
            HudStyle.SetInk(_sentence, card.IsStopped ? AlarmInk : TextInk);
            float sentence = HudStyle.HeightAt(_sentence, Right - BesideX);
            _sentence.Position = new Vector2(BesideX, SentenceTop + Mathf.Floor((SentenceHeight - sentence) / 2f));

            // Whole squares of its grid: 136 tall beside two goods, 176 beside three.
            float frame = HudBlueprint.Square * Mathf.Floor((height - 2f * 10f) / HudBlueprint.Square);
            _blueprint.Size = new Vector2(BlueprintWidth, frame);
            _blueprint.Position = new Vector2(BlueprintX, Mathf.Floor((height - frame) / 2f));
            _blueprint.Show(card.Blueprint, card.BuiltHeight);
            return height;
        }

        private void PlaceTitle(float from, float to)
        {
            _title.Position = new Vector2(from, TitleTop);
            _title.Size = new Vector2(to - from, 0f);
        }

        private void ShowGoods(TowerCard card)
        {
            while (_goods.Count < card.Goods.Count)
            {
                _goods.Add(new GoodRow(Plate, _goods.Count));
            }
            // One good stands in the middle of the room two take.
            float first = GoodsTop + Mathf.Max(0, LeastGoods - card.Goods.Count) * GoodHeight / 2f;
            for (int i = 0; i < _goods.Count; i++)
            {
                bool shown = i < card.Goods.Count;
                _goods[i].Visible = shown;
                if (shown)
                {
                    _goods[i].Show(card.Goods[i], first + i * GoodHeight);
                }
            }
        }

        /// <summary>One good the stage wants: its icon, its name, how much arrives, and a bar of that.</summary>
        public sealed class GoodRow
        {
            private const float IconSize = 32f;
            private const float TextX = BesideX + IconSize + 4f;
            private const float NameGap = 6f;
            private const float BarHeight = 6f;

            private readonly TextureRect _icon = new TextureRect { TextureFilter = ArtTexture.Filter, MouseFilter = Control.MouseFilterEnum.Ignore };
            private string _good;

            internal GoodRow(Control plate, int index)
            {
                _icon.Name = "Icon" + index;
                Name = Ugui.Text("Good" + index, "", HudStyle.SentenceSize, TextInk);
                Rate = Ugui.Text("Rate" + index, "", HudStyle.SentenceSize, TextInk, align: 4);
                Bar = new HudBar { Name = "Bar" + index };
                Bar.Size = new Vector2(Right - TextX, BarHeight);
                foreach (Control child in new Control[] { _icon, Name, Rate, Bar })
                {
                    plate.AddChild(child);
                }
            }

            public Label Name { get; }
            public Label Rate { get; }
            public HudBar Bar { get; }

            internal bool Visible
            {
                set => _icon.Visible = Name.Visible = Rate.Visible = Bar.Visible = value;
            }

            internal void Show(TowerCardGood good, float top)
            {
                if (good.ItemType != _good)
                {
                    _good = good.ItemType;
                    _icon.Texture = ItemIcons.Load(good.ItemType);
                    Name.Text = good.Name;
                }
                Color ink = good.Tone == TowerGoodTone.Stopped ? AlarmInk : TextInk;
                HudStyle.SetInk(Name, ink);
                HudStyle.SetInk(Rate, good.Tone == TowerGoodTone.Pace ? PaceInk : ink);
                Bar.Show(good.Share, good.Tone switch
                {
                    TowerGoodTone.Stopped => AlarmInk,
                    TowerGoodTone.Pace => PaceInk,
                    _ => BarBrass,
                });

                Rate.Text = good.Rate;
                float rate = HudStyle.WidthOf(Rate, good.Rate);
                _icon.Position = new Vector2(BesideX, top + 2f);
                Name.Position = new Vector2(TextX, top + 4f);
                Name.Size = new Vector2(Right - rate - NameGap - TextX, 0f);
                Rate.Position = new Vector2(Right - rate, top + 4f);
                Rate.Size = new Vector2(rate, 0f);
                Bar.Position = new Vector2(TextX, top + 23f);
            }
        }
    }
}
