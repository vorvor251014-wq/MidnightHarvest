using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Direct UI tests for the local shop/trade window: open with a provider, render rows from the
    /// live state, click enabled rows, ignore disabled rows, refresh every frame and close.
    /// The E-open flows for economy and item stations live in EconomyInteractorTests /
    /// ItemInteractorTests; the buttons call the same server-authoritative request RPCs.
    /// </summary>
    public class ShopWindowTests
    {
        [UnityTest]
        public IEnumerator Window_Open_RendersRows_Refreshes_AndCloses()
        {
            ShopWindow window = ShopWindow.Ensure();
            yield return null;
            Assert.IsFalse(window.IsOpen);

            int clicks = 0;
            bool enabled = true;
            window.Open("Test Stall", () => new ShopWindowState
            {
                Title = "Test Stall",
                Info = "Money: 40",
                Rows = new[]
                {
                    new ShopWindowRow { Label = "Buy apple (10)", ButtonLabel = "Buy", Enabled = enabled, OnClick = () => clicks++ },
                    new ShopWindowRow { Label = "Sell pear", ButtonLabel = "Sell", Enabled = false, OnClick = () => clicks += 10 },
                },
            });
            yield return null;

            Assert.IsTrue(window.IsOpen);
            Assert.AreEqual("Test Stall", window.TitleText);
            Assert.AreEqual("Money: 40", window.InfoText);
            Assert.AreEqual(2, window.RowCount);
            Assert.AreEqual("Buy apple (10)", window.GetRowLabel(0));
            Assert.AreEqual("Buy", window.GetRowButtonLabel(0));
            Assert.AreEqual("Sell", window.GetRowButtonLabel(1));
            Assert.IsTrue(window.IsRowEnabled(0));
            Assert.IsFalse(window.IsRowEnabled(1));
            Assert.IsNotNull(window.transform.Find("ShopCanvas/ShopPanel/ShopTitleText"));
            Assert.IsNotNull(window.transform.Find("ShopCanvas/ShopPanel/ShopCloseButton"));

            window.ClickRow(0);
            Assert.AreEqual(1, clicks, "Enabled row invokes its action.");
            window.ClickRow(1);
            Assert.AreEqual(1, clicks, "Disabled row ignores clicks.");

            enabled = false;
            yield return null;
            Assert.IsFalse(window.IsRowEnabled(0), "Row enabled state refreshes from the provider every frame.");

            window.ClickClose();
            yield return null;
            Assert.IsFalse(window.IsOpen);
            UnityEngine.Object.Destroy(window.gameObject);
        }
    }
}
