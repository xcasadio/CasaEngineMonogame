using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering.Depth;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The order of the entries without a sort key at equal z (ADR-0131): the smaller draw order first, then the earlier
/// submission. No GPU: the queue is inspected after <c>FillVertices</c> has sorted it. Every entry carries its identity in
/// the red channel of its colour.
/// </summary>
public class SpriteRendererComponentDrawOrderTests
{
    private const int TextureSize = 16;
    private const int TieCount = 64;

    private static readonly Rectangle Window = new(2, 3, 8, 6);

    // ---- Equal z and equal draw order: the submission order is kept, on both paths ----

    [Fact]
    public void EqualZAndDrawOrder_KeepTheSubmissionOrder_OnTheSpritePath_With64Entries()
    {
        var component = CreateComponent();
        var texture = CreateTexture();

        for (var i = 0; i < TieCount; i++)
        {
            DrawTexture(component, texture, i, 5f, drawOrder: 0);
        }

        component.FillVertices(Matrix.Identity);

        AssertIds(component, Sequence(TieCount));
    }

    [Fact]
    public void EqualZAndDrawOrder_KeepTheSubmissionOrder_OnThePsxQuadPath_With64Entries()
    {
        var component = CreateComponent();
        var texture = CreateTexture();

        for (var i = 0; i < TieCount; i++)
        {
            DrawQuad(component, texture, i, 5f);
        }

        component.FillVertices(Matrix.Identity);

        AssertIds(component, Sequence(TieCount));
    }

    [Fact]
    public void EqualZAndDrawOrder_KeepTheSubmissionOrder_WhenBothPathsAreInterleaved()
    {
        var component = CreateComponent();
        var texture = CreateTexture();

        for (var i = 0; i < TieCount; i++)
        {
            if (i % 2 == 0)
            {
                DrawTexture(component, texture, i, 5f, drawOrder: 0);
            }
            else
            {
                DrawQuad(component, texture, i, 5f);
            }
        }

        component.FillVertices(Matrix.Identity);

        AssertIds(component, Sequence(TieCount));
    }

    [Fact]
    public void Submission_IsTheRankOfTheEntryInTheQueue_OnBothPaths_AndRestartsAfterAClear()
    {
        var component = CreateComponent();
        var texture = CreateTexture();

        DrawTexture(component, texture, 0, 5f, drawOrder: 0);
        DrawQuad(component, texture, 1, 5f);
        DrawTexture(component, texture, 2, 5f, drawOrder: 3);
        AssertSubmissions(component, 0, 1, 2);

        InvokePrivate(component, "Clear");
        DrawQuad(component, texture, 3, 5f);
        DrawTexture(component, texture, 4, 5f, drawOrder: 0);

        AssertSubmissions(component, 0, 1);
    }

    [Fact]
    public void PsxQuadWithAMode_QueuesTwoEntries_OfTwoConsecutiveSubmissions()
    {
        var component = CreateComponent();

        component.DrawPsxQuad(CreateTexture(), Window, new Vector2(0, 4), new Vector2(4, 4), new Vector2(0, 0), new Vector2(4, 0),
            new Color(1, 0, 0, 255), 5f, SpritePsxSemiTransparency.Mode0, Rectangle.Empty);

        AssertSubmissions(component, 0, 1);
    }

    // ---- The draw order ----

    [Fact]
    public void EqualZ_DifferentDrawOrders_GiveTheIncreasingOrder_WhateverTheSubmissionOrder()
    {
        var component = CreateComponent();
        var texture = CreateTexture();

        // The ids are the draw orders; submitted in a scrambled order, on both paths.
        int[] submitted = [5, 2, 9, 0, 7, 3, 8, 1, 6, 4];
        for (var i = 0; i < submitted.Length; i++)
        {
            if (i % 2 == 0)
            {
                DrawTexture(component, texture, submitted[i], 5f, drawOrder: submitted[i]);
            }
            else
            {
                // A quad carries no draw order: it joins the entries of draw order 0, behind them by submission.
                DrawQuad(component, texture, 100 + submitted[i], 5f);
            }
        }

        component.FillVertices(Matrix.Identity);

        // The five quads (draw order 0) come first in their submission order, then the five sprites by increasing draw order.
        AssertIds(component, [102, 100, 103, 101, 104, 5, 6, 7, 8, 9]);
    }

    [Fact]
    public void EqualZ_NegativeAndPositiveDrawOrders_AreOrderedAroundZero()
    {
        var component = CreateComponent();
        var texture = CreateTexture();

        DrawTexture(component, texture, 1, 5f, drawOrder: 4);
        DrawTexture(component, texture, 2, 5f, drawOrder: -4);
        DrawTexture(component, texture, 3, 5f, drawOrder: 0);

        component.FillVertices(Matrix.Identity);

        AssertIds(component, [2, 3, 1]);
    }

    [Fact]
    public void DifferentZ_KeepTheLargerZFirst_WhateverTheDrawOrder()
    {
        var component = CreateComponent();
        var texture = CreateTexture();

        DrawTexture(component, texture, 1, 1f, drawOrder: -10);
        DrawTexture(component, texture, 2, 3f, drawOrder: 10);
        DrawTexture(component, texture, 3, 2f, drawOrder: 0);

        component.FillVertices(Matrix.Identity);

        AssertIds(component, [2, 3, 1]);
    }

    [Fact]
    public void DrawOrder_OfTheSpriteOverloads_ReachesTheEntry()
    {
        var component = CreateComponent();
        var sprite = CreateSprite();

        component.DrawSprite(sprite, Vector2.Zero, 0f, Vector2.One, Color.White, 5f, false, SpriteEffects.None, Rectangle.Empty, 11);
        component.DrawSprite(sprite, Vector2.Zero, 0f, Vector2.One, Color.White, 5f, SpriteBlendMode.AlphaBlend, 12);
        component.DrawSprite(sprite, Vector2.Zero, 0f, Vector2.One, Color.White, 5f, SpriteBlendMode.AlphaBlend, Rectangle.Empty, 13);
        component.DrawSprite(sprite, Vector2.Zero, 0f, Vector2.One, Color.White, 5f, false, SpriteEffects.None, Rectangle.Empty);
        component.DrawSprite(sprite, Vector2.Zero, 0f, Vector2.One, Color.White, 5f, SpriteBlendMode.AlphaBlend);
        component.DrawSprite(CreateTexture(), Window, Point.Zero, Vector2.Zero, 0f, Vector2.One, Color.White, 5f, SpriteEffects.None, true, 14);

        var entries = GetSpriteDatas(component);
        Assert.Equal(6, entries.Count);
        Assert.Equal(11, (int)GetField(entries[0]!, "DrawOrder"));
        Assert.Equal(12, (int)GetField(entries[1]!, "DrawOrder"));
        Assert.Equal(13, (int)GetField(entries[2]!, "DrawOrder"));
        Assert.Equal(0, (int)GetField(entries[3]!, "DrawOrder"));
        Assert.Equal(0, (int)GetField(entries[4]!, "DrawOrder"));
        Assert.Equal(14, (int)GetField(entries[5]!, "DrawOrder"));
        Assert.True((bool)GetField(entries[5]!, "IgnoresDepth"));
        for (var i = 0; i < 6; i++)
        {
            Assert.False((bool)GetField(entries[i]!, "HasSortKey"));
        }
    }

    // ---- Pool reuse ----

    [Fact]
    public void ReusedEntries_NeverKeepTheDrawOrderOfAPreviousFrame()
    {
        var component = CreateComponent();
        var texture = CreateTexture();

        // Two stale entries in the pool, both with a non-zero draw order.
        DrawTexture(component, texture, 1, 5f, drawOrder: 7);
        DrawTexture(component, texture, 2, 5f, drawOrder: 9);
        component.FillVertices(Matrix.Identity);
        InvokePrivate(component, "Clear");
        Assert.Empty(GetSpriteDatas(component));

        // The entries the core queued carry its own assignment, so a missing assignment there would leave nothing stale to
        // see. Poison the pool itself: every pooled entry now holds a draw order and a rank no call would write.
        PoisonPool(component);

        // One entry per path, each reusing a stale entry.
        DrawQuad(component, texture, 3, 5f);
        component.DrawSprite(texture, Window, Point.Zero, Vector2.Zero, 0f, Vector2.One, new Color(4, 0, 0, 255), 5f, SpriteEffects.None, false);

        var entries = GetSpriteDatas(component);
        Assert.Equal(2, entries.Count);
        Assert.Equal(0, (int)GetField(entries[0]!, "DrawOrder"));
        Assert.Equal(0, (int)GetField(entries[1]!, "DrawOrder"));
        Assert.Equal(0, (int)GetField(entries[0]!, "Submission"));
        Assert.Equal(1, (int)GetField(entries[1]!, "Submission"));
    }

    // ---- Translucent entries (ADR-0170) ----

    [Fact]
    public void TranslucentEntries_ComeAfterTheOthers_ByDrawOrder_ThenFarthestFirst()
    {
        var component = CreateComponent();
        var sprite = CreateSprite();

        // Opaque entries keep the larger z first; translucent ones come after them, the draw order first (ADR-0571).
        DrawPlaced(component, sprite, 0, 1f, drawOrder: 0, translucent: true);
        DrawPlaced(component, sprite, 1, 9f, drawOrder: 0, translucent: false);
        DrawPlaced(component, sprite, 2, -3f, drawOrder: 5, translucent: true);
        DrawPlaced(component, sprite, 3, 2f, drawOrder: 0, translucent: false);
        DrawPlaced(component, sprite, 4, 3f, drawOrder: 1, translucent: true);
        DrawPlaced(component, sprite, 6, -1f, drawOrder: 0, translucent: true);
        DrawPlaced(component, sprite, 7, 8f, drawOrder: -1, translucent: true);
        DrawTexture(component, CreateTexture(), 5, 0f, drawOrder: 0);

        component.FillVertices(Matrix.Identity);

        AssertIds(component, [1, 3, 5, 7, 6, 0, 4, 2]);
    }

    // Three sprites on the x axis at x = 0, 1 and 2, each at a z of its own.
    [Theory]
    [InlineData(0f, 0f, 10f, new[] { 3, 1, 2 })] // towards the smaller z: z -4, 0, 4
    [InlineData(0f, 0f, -10f, new[] { 2, 1, 3 })] // towards the larger z
    [InlineData(10f, 0f, 0f, new[] { 1, 2, 3 })] // along x: the z does not count
    [InlineData(-10f, 0f, 0f, new[] { 3, 2, 1 })]
    public void TranslucentEntries_FollowTheDepthInTheView_NotTheWorldZ(float eyeX, float eyeY, float eyeZ, int[] expected)
    {
        var component = CreateComponent();
        var sprite = CreateSprite();
        QueuePlaced(component, sprite, 1, new Vector3(0f, 0f, 0f));
        QueuePlaced(component, sprite, 2, new Vector3(1f, 0f, 4f));
        QueuePlaced(component, sprite, 3, new Vector3(2f, 0f, -4f));

        component.FillVertices(Matrix.CreateLookAt(new Vector3(eyeX, eyeY, eyeZ), Vector3.Zero, Vector3.Up));

        AssertIds(component, expected);
    }

    [Fact]
    public void TranslucentEntries_OfOnePlaneSeenAtAnAngle_FollowTheirDrawOrder()
    {
        var component = CreateComponent();
        var sprite = CreateSprite();
        QueuePlaced(component, sprite, 1, new Vector3(-5f, 0f, 0f), drawOrder: 2);
        QueuePlaced(component, sprite, 2, new Vector3(5f, 0f, 0f), drawOrder: 1);
        QueuePlaced(component, sprite, 3, new Vector3(0f, 0f, 0f), drawOrder: 0);

        component.FillVertices(Matrix.CreateLookAt(new Vector3(10f, 0f, 10f), Vector3.Zero, Vector3.Up));

        AssertIds(component, [3, 2, 1]);
    }

    [Fact]
    public void TheDepthOfATranslucentEntry_IsTheOneOfTheCentreOfItsQuad_NotOfItsOrigin()
    {
        var component = CreateComponent();
        var sprite = CreateSprite();

        // The quad of a sprite extends towards +x from its origin: turned by a quarter turn around y it extends along z.
        QueuePlaced(component, sprite, 1, new Vector3(0f, 0f, 0f), rotation: Matrix.CreateRotationY(-MathHelper.PiOver2));
        QueuePlaced(component, sprite, 2, new Vector3(0f, 0f, 1f));

        component.FillVertices(Matrix.Identity);

        // The centre of the first is at z = 4 (half of a width of 8), in front of the second.
        AssertIds(component, [2, 1]);
    }

    [Fact]
    public void TheDepthOfAnEntryFacingTheCamera_IsTheOneOfItsDrawnQuad()
    {
        var component = CreateComponent();
        var sprite = CreateSprite();

        // Seen from +x, the quad of the first extends towards smaller z once it faces the camera, so its centre keeps x = 0.
        // With its plain matrix its centre would be at x = 4, in front of the second.
        component.DrawSprite(sprite, Matrix.Identity, new Color(1, 0, 0, 255), 1f, SpriteBlendMode.AlphaBlend, 0, true, Rectangle.Empty,
            drawDebug: false, screenTexelOwner: null, faceCamera: true);
        QueuePlaced(component, sprite, 2, new Vector3(-2f, 0f, 0f));

        component.FillVertices(Matrix.CreateLookAt(new Vector3(20f, 0f, 0f), Vector3.Zero, Vector3.Up));

        // The second has its centre at x = 2.
        AssertIds(component, [1, 2]);
    }

    // ---- One sequence for the whole queue (ADR-0571) ----

    // Entries without a key, opaque and translucent, with entries whose key equals the default one: every submission order
    // must give the same queue.
    [Fact]
    public void EntriesWithAndWithoutAKeyEqualToTheDefaultOne_HaveOneOrder_WhateverTheSubmissionOrder()
    {
        Action<SpriteRendererComponent, Sprite, Texture2D>[] submissions =
        [
            (c, _, t) => DrawTexture(c, t, 0, 9f, drawOrder: 0),
            (c, _, t) => DrawKeyed(c, t, 1, 5f),
            (c, _, t) => DrawTexture(c, t, 2, 1f, drawOrder: 0),
            (c, s, _) => DrawPlaced(c, s, 3, 2f, drawOrder: 0, translucent: true),
            (c, s, _) => DrawPlaced(c, s, 4, 7f, drawOrder: 0, translucent: true),
            (c, s, _) => DrawPlaced(c, s, 5, 7f, drawOrder: 1, translucent: true),
        ];

        foreach (var order in Permutations(submissions.Length))
        {
            var component = CreateComponent();
            var sprite = CreateSprite();
            var texture = CreateTexture();
            foreach (var index in order)
            {
                submissions[index](component, sprite, texture);
            }

            component.FillVertices(Matrix.Identity);

            AssertIds(component, [0, 1, 2, 3, 4, 5]);
        }
    }

    [Fact]
    public void APositionThatIsNotANumber_KeepsTheOrderOfTheOtherEntries()
    {
        foreach (var order in Permutations(6))
        {
            var component = CreateComponent();
            var sprite = CreateSprite();
            var texture = CreateTexture();
            foreach (var index in order)
            {
                switch (index)
                {
                    case 0: DrawTexture(component, texture, 0, 5f, drawOrder: 0); break;
                    case 1: DrawTexture(component, texture, 1, 3f, drawOrder: 0); break;
                    case 2: DrawTexture(component, texture, 2, float.NaN, drawOrder: 0); break;
                    case 3: DrawPlaced(component, sprite, 3, float.NaN, drawOrder: 0, translucent: true); break;
                    case 4: DrawPlaced(component, sprite, 4, 1f, drawOrder: 0, translucent: true); break;
                    default: DrawPlaced(component, sprite, 5, 2f, drawOrder: 0, translucent: true); break;
                }
            }

            component.FillVertices(Matrix.Identity);

            AssertIds(component, [0, 1, 2, 3, 4, 5]);
        }
    }

    [Fact]
    public void EntriesOfOneKey_FollowTheirZ_ThenTheirSubmission()
    {
        var component = CreateComponent();
        var texture = CreateTexture();
        for (var i = 0; i < TieCount; i++)
        {
            DrawKeyed(component, texture, i, 5f);
        }

        DrawKeyed(component, texture, 200, 6f);
        component.FillVertices(Matrix.Identity);

        AssertIds(component, [200, .. Sequence(TieCount)]);
    }

    [Fact]
    public void Translucent_ReachesTheEntry_AndReusedEntriesNeverKeepIt()
    {
        var component = CreateComponent();
        var sprite = CreateSprite();

        DrawPlaced(component, sprite, 1, 5f, drawOrder: 0, translucent: true);
        component.DrawSprite(sprite, Matrix.Identity, Color.White, SpriteBlendMode.Subtractive, 0, Rectangle.Empty, drawDebug: false);
        var entries = GetSpriteDatas(component);
        Assert.True((bool)GetField(entries[0]!, "Translucent"));
        Assert.False((bool)GetField(entries[1]!, "Translucent"));

        component.FillVertices(Matrix.Identity);
        InvokePrivate(component, "Clear");

        // Both enqueue paths reuse the stale translucent entry and must reset it.
        DrawQuad(component, CreateTexture(), 2, 5f);
        DrawTexture(component, CreateTexture(), 3, 5f, drawOrder: 0);
        entries = GetSpriteDatas(component);
        Assert.False((bool)GetField(entries[0]!, "Translucent"));
        Assert.False((bool)GetField(entries[1]!, "Translucent"));
    }

    // ---- Colour scale (ADR-0171) ----

    [Fact]
    public void ShaderColor_ScalesRedGreenAndBlue_AndKeepsAlpha()
    {
        var value = SpriteRendererComponent.ToShaderColor(new Color(128, 64, 255, 51), 1.125f);

        Assert.Equal(128 / 255f * 1.125f, value.X, 6);
        Assert.Equal(64 / 255f * 1.125f, value.Y, 6);
        Assert.Equal(255 / 255f * 1.125f, value.Z, 6);
        Assert.Equal(51 / 255f, value.W, 6);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(-0.5f)]
    [InlineData(2.5f)]
    public void DrawSprite_WithAColorScaleOutsideZeroToTwo_Throws(float colorScale)
    {
        var component = CreateComponent();

        Assert.Throws<ArgumentOutOfRangeException>(() => component.DrawSprite(CreateSprite(), Matrix.Identity, Color.White, colorScale,
            SpriteBlendMode.Opaque, 0, false, Rectangle.Empty, drawDebug: false));
    }

    [Fact]
    public void ColorScale_ReachesTheEntry_AndReusedEntriesNeverKeepIt()
    {
        var component = CreateComponent();
        var sprite = CreateSprite();

        component.DrawSprite(sprite, Matrix.Identity, Color.White, 2f, SpriteBlendMode.Opaque, 0, false, Rectangle.Empty, drawDebug: false);
        component.DrawSprite(sprite, Matrix.Identity, Color.White, 0.5f, Key(1), SpriteBlendMode.Opaque, Rectangle.Empty, drawDebug: false);
        var entries = GetSpriteDatas(component);
        Assert.Equal(2f, (float)GetField(entries[0]!, "ColorScale"));
        Assert.Equal(0.5f, (float)GetField(entries[1]!, "ColorScale"));

        component.FillVertices(Matrix.Identity);
        InvokePrivate(component, "Clear");

        // Both enqueue paths reuse the stale scaled entries and must reset them.
        DrawQuad(component, CreateTexture(), 2, 5f);
        DrawTexture(component, CreateTexture(), 3, 5f, drawOrder: 0);
        entries = GetSpriteDatas(component);
        Assert.Equal(1f, (float)GetField(entries[0]!, "ColorScale"));
        Assert.Equal(1f, (float)GetField(entries[1]!, "ColorScale"));
    }

    // ---- Keyed entries ----

    [Fact]
    public void KeyedEntries_KeepTheirComparison_AndIgnoreTheDrawOrder()
    {
        var component = CreateComponent();
        var texture = CreateTexture();

        component.DrawSprite(texture, Window, Point.Zero, Vector2.Zero, 0f, Vector2.One, new Color(1, 0, 0, 255), 5f, Key(30), SpriteEffects.None);
        component.DrawSprite(texture, Window, Point.Zero, Vector2.Zero, 0f, Vector2.One, new Color(2, 0, 0, 255), 5f, Key(10), SpriteEffects.None);
        component.DrawSprite(texture, Window, Point.Zero, Vector2.Zero, 0f, Vector2.One, new Color(3, 0, 0, 255), 5f, Key(20), SpriteEffects.None);

        component.FillVertices(Matrix.Identity);

        AssertIds(component, [2, 3, 1]);
    }

    [Theory]
    [InlineData(-5)]
    [InlineData(5)]
    public void KeyedAgainstUnkeyed_FollowsTheKeys_WhateverTheDrawOrderOfTheUnkeyedEntry(int drawOrder)
    {
        var component = CreateComponent();
        var texture = CreateTexture();
        var keyed = Key(10);

        component.DrawSprite(texture, Window, Point.Zero, Vector2.Zero, 0f, Vector2.One, new Color(1, 0, 0, 255), 5f, keyed, SpriteEffects.None);
        DrawTexture(component, texture, 2, 5f, drawOrder);

        component.FillVertices(Matrix.Identity);

        var keyFirst = keyed.CompareTo(RenderSortKey2D.Default) < 0;
        AssertIds(component, keyFirst ? [1, 2] : [2, 1]);
    }

    // ---- Where the translucent meshes cut the queue (ADR-0570) ----

    // One letter per entry, in the order of the sorted queue: O opaque, B blended without the flag (it writes depth),
    // N opaque and F blended, both ignoring depth. The keys give the place in the queue.
    [Theory]
    [InlineData("", 0)]
    [InlineData("OOO", 3)]
    [InlineData("BB", 0)]
    [InlineData("OOB", 2)]
    [InlineData("BOB", 2)]
    [InlineData("NOO", 0)]
    [InlineData("ONO", 1)]
    [InlineData("OBNO", 1)]
    [InlineData("OOF", 2)]
    [InlineData("OFO", 1)]
    public void TheCut_IsAfterTheLastOpaqueEntry_ThatPrecedesTheFirstOneWithoutDepth(string queue, int expected)
    {
        var component = CreateComponent();
        QueueLetters(component, queue);
        component.FillVertices(Matrix.Identity);

        AssertIds(component, Sequence(queue.Length));
        Assert.Equal(expected, CutOf(component));
    }

    [Fact]
    public void TheCut_LeavesTheTranslucentEntriesAfterIt_AndFollowsTheKeysWhenTheyAreMixed()
    {
        var component = CreateComponent();
        var sprite = CreateSprite();

        DrawPlaced(component, sprite, 1, 9f, drawOrder: 0, translucent: true);
        DrawTexture(component, CreateTexture(), 2, 1f, drawOrder: 0);
        DrawPlaced(component, sprite, 3, 5f, drawOrder: 0, translucent: true);
        component.FillVertices(Matrix.Identity);
        AssertIds(component, [2, 3, 1]);
        Assert.Equal(1, CutOf(component));
        InvokePrivate(component, "Clear");

        // A translucent entry without a key takes the default key, before an opaque entry of the foreground: known limit.
        DrawPlaced(component, sprite, 1, 9f, drawOrder: 0, translucent: true);
        component.DrawSprite(CreateTexture(), Window, Point.Zero, Vector2.Zero, 0f, Vector2.One, new Color(2, 0, 0, 255), 1f,
            new RenderSortKey2D((int)RenderPass2D.Foreground, 0, 0, 0, 0, 0, 0), SpriteEffects.None);
        component.FillVertices(Matrix.Identity);
        AssertIds(component, [1, 2]);
        Assert.Equal(2, CutOf(component));
    }

    // ---- The entries sorted with the translucent meshes (ADR-0571) ----

    // As above, with T for a translucent entry. The run starts at the cut.
    [Theory]
    [InlineData("OTT", 1, 3)]
    [InlineData("OO", 2, 2)]
    [InlineData("OTFT", 1, 2)]
    [InlineData("OFT", 1, 1)]
    [InlineData("OTBT", 1, 2)]
    [InlineData("OBT", 1, 1)]
    [InlineData("TTOT", 3, 4)]
    public void TheSharedRun_StopsAtTheFirstEntry_ThatIsNotTranslucentOrIgnoresDepth(string queue, int start, int end)
    {
        var component = CreateComponent();
        QueueLetters(component, queue);
        component.FillVertices(Matrix.Identity);

        Assert.Equal(start, CutOf(component));
        Assert.Equal(end, component.GetSharedRunEnd(start));
    }

    [Theory]
    [InlineData("OTBT", 4)]
    [InlineData("TOFT", 2)]
    public void TheSharedRun_OfTheNativePass_LooksPastTheEntriesDrawnInTheOtherResolution(string queue, int end)
    {
        var component = CreateComponent();
        QueueLetters(component, queue);
        component.FillVertices(Matrix.Identity);
        component.Pass = SpriteRendererComponent.EntryPass.Blended;

        Assert.Equal(end, component.GetSharedRunEnd(0));
    }

    [Theory]
    [InlineData(0, 0, -5f, -4f, true)] // farther than the mesh
    [InlineData(0, 0, -5f, -5f, false)] // at the same depth the mesh is first
    [InlineData(0, 0, -5f, -6f, false)]
    [InlineData(0, 1, -5f, -4f, false)] // the draw order comes before the distance
    [InlineData(0, -1, -5f, -6f, true)]
    [InlineData(1, 0, -5f, -4f, false)] // the key comes before both
    [InlineData(-1, 0, -5f, -6f, true)]
    public void ATranslucentEntryAgainstAMesh_FollowsTheKey_ThenTheDrawOrder_ThenTheDepth(int orderInLayer, int drawOrder, float depth,
        float meshDepth, bool spriteFirst)
    {
        var component = CreateComponent();
        var world = Matrix.CreateTranslation(0f, 0f, depth);
        if (orderInLayer != 0)
        {
            var key = Key(orderInLayer);
            component.DrawSprite(CreateSprite(), in world, Color.White, 1f, in key, SpriteBlendMode.AlphaBlend, Rectangle.Empty,
                drawDebug: false, screenTexelOwner: null, faceCamera: false, translucent: true);
        }
        else
        {
            DrawPlaced(component, CreateSprite(), 0, depth, drawOrder, translucent: true);
        }

        component.FillVertices(Matrix.Identity);

        Assert.Equal(spriteFirst, component.IsDrawnBefore(0, 0, meshDepth, firstWhenEqual: false));
    }

    // ---- No allocation ----

    [Fact]
    public void QueueingAndSorting_AllocateNothing_OnceThePoolIsWarm()
    {
        var component = CreateComponent();
        var texture = CreateTexture();

        // Warm-up: fills the pool and sizes the vertex array.
        for (var i = 0; i < TieCount; i++)
        {
            DrawTexture(component, texture, i, 5f, drawOrder: i % 3);
            DrawQuad(component, texture, i, 5f);
        }

        component.FillVertices(Matrix.Identity);
        InvokePrivate(component, "Clear");
        var scissor = Rectangle.Empty;
        var color = Color.White;

        var before = AllocationWindow.Start();
        for (var i = 0; i < TieCount; i++)
        {
            component.DrawSprite(texture, Window, Point.Zero, Vector2.Zero, 0f, Vector2.One, color, 5f, SpriteEffects.None, false, i % 3);
            component.DrawPsxQuad(texture, Window, Vector2.Zero, Vector2.UnitX, Vector2.UnitY, Vector2.One, color, 5f,
                SpritePsxSemiTransparency.None, scissor);
        }

        component.FillVertices(Matrix.Identity);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }

    // ---- Helpers ----

    private static void DrawTexture(SpriteRendererComponent component, Texture2D texture, int id, float z, int drawOrder)
    {
        component.DrawSprite(texture, Window, Point.Zero, Vector2.Zero, 0f, Vector2.One, new Color(id, 0, 0, 255), z,
            SpriteEffects.None, false, drawOrder);
    }

    private static void DrawPlaced(SpriteRendererComponent component, Sprite sprite, int id, float z, int drawOrder, bool translucent)
    {
        component.DrawSprite(sprite, Matrix.CreateTranslation(0f, 0f, z), new Color(id, 0, 0, 255), SpriteBlendMode.Subtractive, drawOrder,
            translucent, Rectangle.Empty, drawDebug: false);
    }

    private static void QueuePlaced(SpriteRendererComponent component, Sprite sprite, int id, Vector3 position, int drawOrder = 0,
        Matrix? rotation = null)
    {
        component.DrawSprite(sprite, (rotation ?? Matrix.Identity) * Matrix.CreateTranslation(position), new Color(id, 0, 0, 255),
            SpriteBlendMode.AlphaBlend, drawOrder, translucent: true, Rectangle.Empty, drawDebug: false);
    }

    private static void DrawKeyed(SpriteRendererComponent component, Texture2D texture, int id, float z)
    {
        component.DrawSprite(texture, Window, Point.Zero, Vector2.Zero, 0f, Vector2.One, new Color(id, 0, 0, 255), z,
            RenderSortKey2D.Default, SpriteEffects.None);
    }

    private static IEnumerable<int[]> Permutations(int count)
    {
        var order = Sequence(count);
        while (true)
        {
            yield return order;
            var pivot = count - 2;
            while (pivot >= 0 && order[pivot] > order[pivot + 1])
            {
                pivot--;
            }

            if (pivot < 0)
            {
                yield break;
            }

            var next = count - 1;
            while (order[next] < order[pivot])
            {
                next--;
            }

            (order[pivot], order[next]) = (order[next], order[pivot]);
            Array.Reverse(order, pivot + 1, count - pivot - 1);
        }
    }

    private static void DrawQuad(SpriteRendererComponent component, Texture2D texture, int id, float z)
    {
        component.DrawPsxQuad(texture, Window, new Vector2(0, 4), new Vector2(4, 4), new Vector2(0, 0), new Vector2(4, 0),
            new Color(id, 0, 0, 255), z, SpritePsxSemiTransparency.None, Rectangle.Empty);
    }

    // The keys give the place in the queue, one letter per entry: see the two tests of the cut and of the shared run.
    private static void QueueLetters(SpriteRendererComponent component, string queue)
    {
        for (var i = 0; i < queue.Length; i++)
        {
            var key = Key(i);
            if (queue[i] == 'T')
            {
                component.DrawSprite(CreateSprite(), Matrix.Identity, new Color(i, 0, 0, 255), 1f, in key, SpriteBlendMode.AlphaBlend,
                    Rectangle.Empty, drawDebug: false, screenTexelOwner: null, faceCamera: false, translucent: true);
                continue;
            }

            var blendMode = queue[i] is 'B' or 'F' ? SpriteBlendMode.AlphaBlend : SpriteBlendMode.Opaque;
            component.DrawSprite(CreateTexture(), Window, Point.Zero, Vector2.Zero, 0f, Vector2.One, new Color(i, 0, 0, 255), 5f, key,
                SpriteEffects.None, Rectangle.Empty, blendMode, ignoresDepth: queue[i] is 'N' or 'F');
        }
    }

    private static int CutOf(SpriteRendererComponent component) => (int)GetField(component, "_opaqueEntryEnd");

    private static int[] Sequence(int count)
    {
        var ids = new int[count];
        for (var i = 0; i < count; i++)
        {
            ids[i] = i;
        }

        return ids;
    }

    private static void AssertIds(SpriteRendererComponent component, int[] expected)
    {
        var entries = GetSpriteDatas(component);
        var actual = new int[entries.Count];
        for (var i = 0; i < entries.Count; i++)
        {
            actual[i] = ((Color)GetField(entries[i]!, "Color")).R;
        }

        Assert.Equal(expected, actual);
    }

    private static void AssertSubmissions(SpriteRendererComponent component, params int[] expected)
    {
        var entries = GetSpriteDatas(component);
        var actual = new int[entries.Count];
        for (var i = 0; i < entries.Count; i++)
        {
            actual[i] = (int)GetField(entries[i]!, "Submission");
        }

        Assert.Equal(expected, actual);
    }

    private static RenderSortKey2D Key(int orderInLayer)
    {
        return new RenderSortKey2D((int)RenderPass2D.YSortedWorld, 0, orderInLayer, 0, 0, 0, 0);
    }

    private static Texture2D CreateTexture()
    {
        var texture = (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));
        SetNonPublicField(texture, typeof(Texture2D), "width", TextureSize);
        SetNonPublicField(texture, typeof(Texture2D), "height", TextureSize);
        return texture;
    }

    private static Sprite CreateSprite()
    {
        var sheet = new CasaEngine.Framework.Assets.Textures.Texture { Resource = CreateTexture() };
        var spriteData = new SpriteData { PositionInTexture = Window, Origin = Point.Zero };

        var sprite = (Sprite)RuntimeHelpers.GetUninitializedObject(typeof(Sprite));
        SetBackingField(sprite, nameof(Sprite.Texture), sheet);
        SetBackingField(sprite, nameof(Sprite.SpriteData), spriteData);
        return sprite;
    }

    private static SpriteRendererComponent CreateComponent()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        SetNonPublicField(game, typeof(Game), "_components", new GameComponentCollection());
        var component = new SpriteRendererComponent(game);

        // DrawSprite overloads that read the device scissor go through GraphicsDevice: a service whose device is an
        // uninitialized object answers ScissorRectangle with an empty rectangle.
        var service = new FakeGraphicsDeviceService((GraphicsDevice)RuntimeHelpers.GetUninitializedObject(typeof(GraphicsDevice)));
        var found = false;
        foreach (var owner in new object[] { game, component })
        {
            for (var type = owner.GetType(); type != null; type = type.BaseType)
            {
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.FieldType == typeof(IGraphicsDeviceService))
                    {
                        field.SetValue(owner, service);
                        found = true;
                    }
                }
            }
        }

        Assert.True(found);
        return component;
    }

    private static System.Collections.IList GetSpriteDatas(SpriteRendererComponent component)
    {
        var field = typeof(SpriteRendererComponent).GetField("_spriteDatas", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return (System.Collections.IList)field!.GetValue(component)!;
    }

    private static object GetField(object instance, string fieldName)
    {
        var field = instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return field!.GetValue(instance)!;
    }

    private static void SetNonPublicField(object instance, Type declaringType, string fieldName, object value)
    {
        var field = declaringType.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }

    private static void PoisonPool(SpriteRendererComponent component)
    {
        var field = typeof(SpriteRendererComponent).GetField("_freeSpriteDatas", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        var pool = field!.GetValue(component)!;
        var poolType = pool.GetType();
        var pop = poolType.GetMethod("Pop")!;
        var push = poolType.GetMethod("Push")!;
        var count = (int)poolType.GetProperty("Count")!.GetValue(pool)!;
        Assert.True(count >= 2);

        var entries = new object[count];
        for (var i = 0; i < count; i++)
        {
            entries[i] = pop.Invoke(pool, null)!;
            entries[i].GetType().GetField("DrawOrder")!.SetValue(entries[i], 77);
            entries[i].GetType().GetField("Submission")!.SetValue(entries[i], 99);
        }

        for (var i = 0; i < count; i++)
        {
            push.Invoke(pool, [entries[i]]);
        }
    }

    private static void InvokePrivate(object instance, string methodName)
    {
        var method = instance.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(instance, null);
    }

    private sealed class FakeGraphicsDeviceService : IGraphicsDeviceService
    {
        public FakeGraphicsDeviceService(GraphicsDevice graphicsDevice)
        {
            GraphicsDevice = graphicsDevice;
        }

        public GraphicsDevice GraphicsDevice { get; }

#pragma warning disable CS0067
        public event EventHandler<EventArgs>? DeviceCreated;
        public event EventHandler<EventArgs>? DeviceDisposing;
        public event EventHandler<EventArgs>? DeviceReset;
        public event EventHandler<EventArgs>? DeviceResetting;
#pragma warning restore CS0067
    }
}
