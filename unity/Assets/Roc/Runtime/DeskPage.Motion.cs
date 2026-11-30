using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    public sealed partial class DeskPage
    {
        readonly HashSet<GameObject> tileFlights = new HashSet<GameObject>();
        Coroutine dealMotion;
        Coroutine receiptMotion;
        Vector3 dealRest = Vector3.one;
        Quaternion dealAngle = Quaternion.identity;
        Vector2 receiptRest;
        bool hasDealRest;
        bool hasReceiptRest;

        void ClearMotion()
        {
            if (dealMotion != null) StopCoroutine(dealMotion);
            if (receiptMotion != null) StopCoroutine(receiptMotion);
            dealMotion = receiptMotion = null;
            if (hasDealRest)
            {
                field.localScale = dealRest;
                field.localRotation = dealAngle;
            }
            if (hasReceiptRest && receipts.transform is RectTransform paper) paper.anchoredPosition = receiptRest;
            foreach (var flight in tileFlights)
                if (flight != null) Destroy(flight);
            tileFlights.Clear();
        }

        void PlayDeal(bool freshMonth)
        {
            if (!isActiveAndEnabled) return;
            if (dealMotion != null) StopCoroutine(dealMotion);
            if (!hasDealRest)
            {
                dealRest = field.localScale;
                dealAngle = field.localRotation;
                hasDealRest = true;
            }
            dealMotion = StartCoroutine(Deal(freshMonth));
        }

        IEnumerator Deal(bool freshMonth)
        {
            float duration = freshMonth ? .57f : .35f;
            float fromScale = freshMonth ? .92f : 1.024f;
            var start = dealRest * fromScale;
            var angle = dealAngle * Quaternion.Euler(0, 0, freshMonth ? -2.8f : 1.4f);
            for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
            {
                var progress = Mathf.SmoothStep(0, 1, time / duration);
                field.localScale = Vector3.LerpUnclamped(start, dealRest, progress);
                field.localRotation = Quaternion.SlerpUnclamped(angle, dealAngle, progress);
                yield return null;
            }
            field.localScale = dealRest;
            field.localRotation = dealAngle;
            dealMotion = null;
        }

        void PlayReceiptSlide()
        {
            if (receiptMotion != null) StopCoroutine(receiptMotion);
            var paper = (RectTransform)receipts.transform;
            if (!hasReceiptRest)
            {
                receiptRest = paper.anchoredPosition;
                hasReceiptRest = true;
            }
            receiptMotion = StartCoroutine(SlideReceipt(paper));
        }

        IEnumerator SlideReceipt(RectTransform paper)
        {
            var start = receiptRest + Vector2.up * 29;
            const float duration = .31f;
            for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
            {
                paper.anchoredPosition = Vector2.LerpUnclamped(start, receiptRest, Mathf.SmoothStep(0, 1, time / duration));
                yield return null;
            }
            paper.anchoredPosition = receiptRest;
            receiptMotion = null;
        }

        void PlayTileFlight(TileGraphic source, int slot, int face)
        {
            if (!isActiveAndEnabled || source == null) return;
            var root = (RectTransform)transform;
            var origin = source.face.rectTransform;
            var destination = trayTiles[Mathf.Clamp(slot, 0, trayTiles.Length - 1)].face.rectTransform;
            var start = root.InverseTransformPoint(origin.TransformPoint(origin.rect.center));
            var finish = root.InverseTransformPoint(destination.TransformPoint(destination.rect.center));
            var marker = MakeTile(root, "飞向牌槽", .5f, .5f, .5f, .5f, false);
            PaintTile(marker, face, false, false, false, compact: true);
            var visual = marker.face.rectTransform;
            visual.SetSiblingIndex(modal.transform.GetSiblingIndex());
            visual.pivot = new Vector2(.5f, .5f);
            visual.sizeDelta = origin.rect.size;
            tileFlights.Add(marker.node);
            StartCoroutine(Fly(marker.node, visual, start, finish, destination.rect.size));
        }

        IEnumerator Fly(GameObject node, RectTransform visual, Vector3 start, Vector3 finish, Vector2 finishSize)
        {
            const float duration = .17f;
            var beginSize = visual.sizeDelta;
            for (float time = 0; time < duration; time += Time.unscaledDeltaTime)
            {
                if (node == null) yield break;
                float smoothing = Mathf.SmoothStep(0, 1, time / duration);
                visual.localPosition = Vector3.LerpUnclamped(start, finish, smoothing);
                visual.sizeDelta = Vector2.LerpUnclamped(beginSize, finishSize, smoothing);
                yield return null;
            }
            tileFlights.Remove(node);
            if (node != null) Destroy(node);
        }
    }
}

