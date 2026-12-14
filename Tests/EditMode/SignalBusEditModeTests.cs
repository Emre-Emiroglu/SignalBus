using System;
using NUnit.Framework;

namespace SignalBus.Tests.EditMode
{
    public sealed class SignalBusEditModeTests
    {
        private SignalBus.Runtime.SignalBus _signalBus;

        [SetUp]
        public void SetUp() => _signalBus = new SignalBus.Runtime.SignalBus();

        [Test]
        public void DeclareSignal_ShouldStoreSignalBinding()
        {
            _signalBus.DeclareSignal<TestSignal>();
            
            Assert.DoesNotThrow(() => _signalBus.Subscribe<TestSignal>(_ => { }));
        }

        [Test]
        public void DeclareSignal_DuplicateDeclaration_ShouldThrowException()
        {
            _signalBus.DeclareSignal<TestSignal>();
            
            Assert.Throws<InvalidOperationException>(() => _signalBus.DeclareSignal<TestSignal>());
        }

        [Test]
        public void Subscribe_Unsubscribe_ShouldNotThrow()
        {
            _signalBus.DeclareSignal<TestSignal>();
            
            Assert.DoesNotThrow(() => _signalBus.Subscribe<TestSignal>(Receiver));
            
            Assert.DoesNotThrow(() => _signalBus.Unsubscribe<TestSignal>(Receiver));
        }

        [Test]
        public void Subscribe_WithoutDeclaration_ShouldThrowException() =>
            Assert.Throws<InvalidOperationException>(() => _signalBus.Subscribe<TestSignal>(_ => { }));

        [Test]
        public void Unsubscribe_WithoutDeclaration_ShouldThrowException() =>
            Assert.Throws<InvalidOperationException>(() => _signalBus.Unsubscribe<TestSignal>(_ => { }));
        
        [Test]
        public void Fire_ReceiverUnsubscribesItself_ShouldNotThrowAndShouldRunOnce()
        {
            int callCount = 0;

            _signalBus.DeclareSignal<TestSignal>();

            void OneShotReceiver(TestSignal signal)
            {
                callCount++;

                _signalBus.Unsubscribe<TestSignal>(OneShotReceiver);
            }

            _signalBus.Subscribe<TestSignal>(OneShotReceiver);
            _signalBus.Subscribe<TestSignal>(Receiver);

            Assert.DoesNotThrow(() => _signalBus.Fire(new TestSignal()));
            Assert.DoesNotThrow(() => _signalBus.Fire(new TestSignal()));

            Assert.AreEqual(1, callCount);
        }

        [Test]
        public void Fire_ReceiverSubscribesAnotherReceiver_ShouldNotThrow()
        {
            int callCount = 0;

            _signalBus.DeclareSignal<TestSignal>();

            void LateReceiver(TestSignal signal) => callCount++;

            void FirstReceiver(TestSignal signal)
            {
                _signalBus.Unsubscribe<TestSignal>(FirstReceiver);
                _signalBus.Subscribe<TestSignal>(LateReceiver);
            }

            _signalBus.Subscribe<TestSignal>(FirstReceiver);

            Assert.DoesNotThrow(() => _signalBus.Fire(new TestSignal()));

            _signalBus.Fire(new TestSignal());

            Assert.AreEqual(1, callCount);
        }

        private static void Receiver(TestSignal signal) { }

        private class TestSignal {}
    }
}