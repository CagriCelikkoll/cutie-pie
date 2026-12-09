using System.Collections.Generic;
using UnityEngine;

namespace CutiePie.Core
{
    /// <summary>
    /// Geri tuşu işleyicisi (Android geri tuşu / hareketi; editörde ve PC'de Escape).
    /// HandleBack true dönerse geri olayı tüketilmiştir; false dönerse bir alttaki işleyiciye sorulur.
    /// </summary>
    public interface IBackHandler
    {
        bool HandleBack();
    }

    /// <summary>
    /// Geri tuşunu tek yerden dinleyen servis. Erişim: GameManager.Instance.Back.
    /// Kullanım (her sahnenin ekranı):
    /// - OnEnable'da GameManager.Instance.Back.Register(this), OnDisable'da Unregister(this).
    /// - HandleBack'te en üstte açık olan şeyi kapatıp true döner; yapacak bir şey yoksa false.
    /// Sıra: en son kaydolan önce sorulur; false dönerse bir önceki kaydolana geçilir. Hiçbiri tüketmezse hiçbir şey olmaz
    /// (uygulama küçülmez; Input.backButtonLeavesApp false kalır).
    /// Tuş GameManager.Update'te karede en fazla bir kez okunur (eski Input Manager: KeyCode.Escape; Android geri tuşu
    /// ve Predictive Back açıkken geri hareketi de Escape olarak gelir). Handle() testlerden ve ekrandaki butonlardan da
    /// çağrılabilir.
    /// </summary>
    public sealed class BackService
    {
        private readonly List<IBackHandler> _handlers = new List<IBackHandler>();
        private readonly List<IBackHandler> _snapshot = new List<IBackHandler>();
        private int _lastHandledFrame = -1;

        /// <summary>false iken tuş yok sayılır (Handle() da false döner).</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>Kayıtlı işleyici sayısı.</summary>
        public int Count => _handlers.Count;

        /// <summary>İşleyiciyi en üste ekler; zaten kayıtlıysa en üste taşır. null yok sayılır.</summary>
        public void Register(IBackHandler handler)
        {
            if (handler == null)
            {
                return;
            }

            _handlers.Remove(handler);
            _handlers.Add(handler);
        }

        /// <summary>İşleyiciyi kaldırır; kayıtlı değilse bir şey olmaz.</summary>
        public void Unregister(IBackHandler handler)
        {
            if (handler != null)
            {
                _handlers.Remove(handler);
            }
        }

        /// <summary>
        /// Geri tuşuna basılmış gibi işleyicilere en üstten başlayarak sorar; biri true dönünce durur.
        /// İşleyici sırasında kayıt değişse de (ör. sahne geçişi) o anki sıra kullanılır; bu arada kaldırılan işleyiciye sorulmaz.
        /// Yok edilmiş Unity nesneleri atlanır. Tüketildiyse true.
        /// </summary>
        public bool Handle()
        {
            if (!Enabled || _handlers.Count == 0)
            {
                return false;
            }

            _snapshot.Clear();
            _snapshot.AddRange(_handlers);
            try
            {
                for (int i = _snapshot.Count - 1; i >= 0; i--)
                {
                    IBackHandler handler = _snapshot[i];
                    if (!_handlers.Contains(handler) || IsDestroyed(handler))
                    {
                        continue;
                    }

                    if (handler.HandleBack())
                    {
                        return true;
                    }
                }
            }
            finally
            {
                _snapshot.Clear();
            }

            return false;
        }

        /// <summary>GameManager.Update'ten çağrılır: geri tuşu bu karede basıldıysa Handle().</summary>
        public void Tick()
        {
            if (!Input.GetKeyDown(KeyCode.Escape) || Time.frameCount == _lastHandledFrame)
            {
                return;
            }

            _lastHandledFrame = Time.frameCount;
            Handle();
        }

        // Kayıtlı MonoBehaviour yok edilmiş ama Unregister çağrılmamışsa (ör. OnDisable atlandı) güvenle atlanır.
        private static bool IsDestroyed(IBackHandler handler) => handler is Object unityObject && unityObject == null;
    }
}
